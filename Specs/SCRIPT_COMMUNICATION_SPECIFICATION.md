# NullByte Inter-Script Communication — Specification

**Status:** Draft v0.1 — for review before implementation
**Date:** 2026-12-15

This document specifies runtime communication between simultaneously running player scripts: a new
`nb.Queues` sub-API of named, bounded FIFO queues shared by all script processes in the current game
session. One script writes values to a named queue; any script may read them back, each value going to
exactly one reader. The design follows the Bitburner ports family (verified semantics in §2), with
deliberate NullByte deviations recorded where they occur.

Decisions proposed by this draft (review may change them; see §17):

- Primitive: **named FIFO queues**, not numbered ports, pub/sub topics, a shared-memory blackboard, or
  per-process mailboxes (§5).
- Ownership: the queue registry lives in **`NullByte.Scripting`** (process infrastructure beside
  `nb.Storage` and the process table), not in Core/Domain (§9). The Core-owned alternative is fully
  costed as the fallback (§5.1, §17 Q1).
- Persistence: **ephemeral** — queues are runtime execution state, reset on save/load, exactly as
  Bitburner ports reset on restart (§11).
- Blocking: `ReadAsync` blocks (asynchronously, cancellable); writes are non-blocking (`TryWriteAsync`
  returns `false` when full) in v1 (§7, §8.4).

Related documents: `AGENTS.md` (runtime design rules), `ARCHITECTURE.md` (scripting sections),
`CODEBASE.md`, `DECISIONS.md` ##3–5, ##9, ##11, ##12, ##35, ##41–49, ##51, `SCRIPT_OUTPUT_SPECIFICATION.md`
(format precedent for scripting specs), `M8_SPECIFICATION.md` (capability enforcement, DECISIONS ##51).
Treat the implementation as authoritative where older documents differ.

---

## 1. Purpose

Long-running automation in NullByte is built from multiple cooperating script processes (a coordinator
launching workers, a data-gathering script feeding a trading script, a generic worker pool pulling jobs).
Today those processes have **no typed, notified channel to each other**:

- `nb.Storage` is explicitly process-local (DECISIONS ##48: it "lives and dies with this process").
- `nb.Files` is shared but per-server, text-only (scripts hand-serialize), persisted in the save, and
  poll-only — no script-facing change notification.
- Launch arguments are immutable and one-way, available only at spawn.
- Everything else is polling: `PsAsync`/`ScriptRunningAsync` plus `SleepAsync` loops.

This spec adds the missing data channel: **receiver-visible FIFO queues** a script can `await` on, so a
consumer wakes when work/results arrive instead of polling. In scope for v1: the `nb.Queues` ScriptApi
surface, the in-host queue registry and its lifecycle, value normalization/cloning rules, bounds and
rejection semantics, and tests. Out of scope: persisted queues, blocking writes, pub/sub topics, shared
state/blackboard keys, per-host scoping, terminal/WPF inspection surfaces, and any bridge into Core
facts/progression (§14).

## 2. Bitburner reference semantics (verified 2026-12-15)

Fetched from the official `bitburner-official/bitburner-src` API documentation and source
(`Port`/`NetscriptPort` docs, `NetscriptPort.ts`, `Settings.ts`). Facts marked *verified* come from
primary docs/source; inference is labelled.

| Aspect | Bitburner behaviour |
|---|---|
| Identity | Positive-integer port numbers; **shared across all hosts**; created implicitly by first write |
| Data | Arbitrary JS values, `structuredClone`d on write |
| Capacity | Bounded queue; "50" is widely reported but only indirectly verified (a save snippet in GitHub issue #2510); the API docs do not state a number |
| `write` when full | **Evicts the oldest element and returns it**; does not block |
| `tryWrite` when full | Returns `false`, writes nothing |
| `read` | Destructive pop; empty returns the sentinel string `"NULL PORT DATA"` |
| `peek` | First element without removing; same sentinel when empty |
| `nextWrite` | Promise resolving on the next write ("sleeps until the port is written to"); docs do not state whether it resolves immediately if data is already queued |
| Lifecycle | Contents **reset on game restart**; a port entry is freed when its queue empties |
| Modern API | `ns.getPortHandle` etc. documented as obsolete in favour of `ns.port.*` handles |

Known idioms (docs and community issues #1189/#1190): port-as-completion-signal (worker writes to
port = its PID; batcher awaits `nextWrite` on all), port-as-latest-value mailbox (`clear` then `write`,
consumer `peek`s), and queuing-service scripts draining input ports into an output port.

**What transfers to NullByte:** named/numbered FIFO, game-wide sharing, clone-on-write, non-blocking
operations, a wake-up primitive, reset-on-restart.

**What does not transfer, deliberately:**

- *Numbering.* NullByte already uses "port" exclusively for server ports (`OpenPortAsync`,
  `GetServerPortsAsync`, Domain `ServerPort`). `nb.Port.Write(1, …)` would collide conceptually and in
  RAM-cost accounting. String ids are also NullByte's established convention (DECISIONS ##44).
- *Evict-on-full `write`.* Silent data loss unless the caller inspects the return, and in C# the
  "evicted value vs stored null" ambiguity needs a wrapper. NullByte ships only `TryWrite` semantics:
  refusal is reported, never silent loss (§8.3).
- *Port-as-PID completion idiom.* Solves a JS problem (`ns.hack()` returns a PID) that NullByte does
  not have: `await nb.Server.HackAsync()` returns its result directly to the calling script.
- *Sentinel empty value.* Replaced by a result type (`TryRead` found-flag) so a stored `null` stays
  distinguishable from "empty" (§7.2).

## 3. Current state (verified in code, 2026-12-15)

Facts that shape the design:

- **Script surface.** Player scripts are C# top-level statements compiled by `ScriptCompiler` into an
  `async Task Run(IScriptApi nb, string[] args)` body in a collectible `AssemblyLoadContext`
  (`Scripting/Runtime/ScriptRunner.cs`). Every gameplay `nb.*` call routes through Core's command/query
  pipeline as `Actor.Script(pid)` and maps rejections to `ScriptApiException` codes
  (`Scripting/Adapters/ScriptApiAdapter.cs`). The documented exceptions — direct snapshot reads, print
  callbacks, the in-memory process table, and (by DECISIONS ##48) `nb.Storage` — live in the scripting
  host and bypass Core.
- **`nb.Storage` mechanics** (`Scripting/Runtime/ScriptStorageDictionary.cs`): one lock-guarded
  dictionary per process, entirely outside Core. Values are normalized before the lock (closed algebra:
  `null`, `string`, `bool`, integrals coerced to `int`/`long`, finite `float`/`double`/`decimal` coerced
  to `double`, nested lists and string-keyed dictionaries; depth ≤ 32, cycles rejected) and deep-cloned
  in and out. **No entry-count or total-size cap** — ##48 leaves that as future work; queues must not
  repeat the omission (§12). Storage is persisted per process via `IScriptProcessPersistence`
  (DECISIONS ##48) and captured by `ScriptService.CaptureProcesses()` *after* the owner-thread Domain
  snapshot — an accepted coherence gap for process-local data.
- **Scripting security analyzer** (`Scripting/Compilation/ScriptSecurityAnalyzer.cs`): synchronous waits
  (`.Result`, `.Wait()`, `GetAwaiter().GetResult()`, NB1008) and background-thread APIs (`Task.Run`,
  `ContinueWith`, NB1007) are banned; loops must await a yield point (NB1009), and an `await` of any
  `NullByte.ScriptApi`-namespace method counts as one. Queue methods declared in ScriptApi therefore
  satisfy NB1009 with no analyzer change, and a blocking read must be `Task`-returning like every other
  effectful `nb.*` call.
- **Process lifecycle.** `ScriptService` (a singleton registered in `App.xaml.cs` as both
  `IScriptLauncher` and `IScriptProcessPersistence`) owns the process table and RAM reservations in
  memory (DECISIONS ##43). Each process has a per-process cancellation token; killing a process cancels
  it, which also submits owner-scoped Core operation cancellation (DECISIONS ##11). Session replacement
  (`OnSessionChanged` → `KillAll`, under `sessionGate`) kills every process. PIDs are monotonic per
  `ScriptService` lifetime and **change on every save/load restart**; scripts learn a child PID only
  from `RunAsync`/`ExecAsync` returns or `PsAsync`.
- **Timed operations are game-time clocks.** `SleepAsync` and hacks complete only when the fixed-step
  clock advances them (`TimedOperation` requires duration > 0; paused ⇒ never completes). A queue read
  is *not* a game-time wait, so Core timed operations cannot express it (§5.1).
- **Capability enforcement exists** for Core-routed ScriptApi calls (DECISIONS ##51, M8.2): the adapter
  authorizes mapped queries/commands against the capability projection. Direct process-launcher
  operations are separately gated at the ScriptApi adapter boundary (`scripts.execute`, `scripts.inspect`
  and `scripts.control`), because they bypass `IGame.SubmitAsync`. `Print` and `Storage` remain
  process-local host facilities outside capability gating. Section 9.3 records the consequence for
  queues and §17 Q5 asks for explicit confirmation.
- **No existing channel to build on.** Grep finds no publish/subscribe/topic mechanism in
  `NullByte.ScriptApi`. `nb.Files` writes go through Core `ServerFileCommand` into the Domain VFS
  (persisted, text-only, per-server); its change events go to UI consumers coalesced at tick boundaries,
  never to scripts.

## 4. Goals and non-goals

### Goals

1. Any running script process can publish typed values to a named queue and any other (or the same)
   process can consume them, waking on arrival without polling.
2. Exactly-once consumption: each value is delivered to exactly one reader, in write order.
3. Values are inert host-owned data (the `nb.Storage` algebra), deep-cloned across the boundary — a
   writer mutating its list afterwards cannot corrupt queued state, and no script assembly types,
   delegates, or live objects cross processes.
4. Bounded everything: queue depth, queue count, item size, waiter counts (§12). Rejections are
   `ScriptApiException` with stable codes, before any mutation.
5. Zero impact on Domain, the Core command pipeline, the tick loop, and the save format in v1.

### Non-goals

- No generic event bus, and no bridge to Core facts/events/progression (DECISIONS ##12, M8 spec §2.2).
  Queue traffic never matches a condition, grants a capability, or reaches narrative delivery.
- No persistence of queue contents or waiters in v1 (§11); no save-format change.
- No per-host or per-process addressing/scoping in v1; names are session-global (§14 records the
  per-host variant as deferred).
- No blocking write, no timeouts, no handles object (`getPortHandle` analogue) in v1.
- No terminal/WPF inspection command in v1.
- No synchronous queue API, no callbacks into subscriber code.

## 5. Alternatives considered

Three designs were investigated in depth (plus variants). Summary matrix; details in the subsections.

| | **A. FIFO queues** | **B. Pub/sub topics** | **C. Shared blackboard** |
|---|---|---|---|
| Primitive | Named queue, competing consumers | Broadcast, copy per subscriber | `(channel,key)→value+version`, `WaitForChange`, CAS |
| Best pattern | Work distribution, result streams | "Tell everyone" events | Coordinator state: target, config, counters |
| Weak pattern | Broadcast steals items; latest-value is awkward | Work queues duplicate jobs to all workers | Event streams coalesce to latest (lossy) |
| Owner (proposed) | Core registry, owner thread | Scripting bus | Scripting store + Core persistence port |
| Blocking wait | New owner-thread waiter primitive | `Channel` per subscriber | TCS per key |
| Persistence | Ephemeral (recommended) | Ephemeral | Persisted (recommended by its investigator) |
| Effort | M non-blocking; L with blocking | M | M persisted; S/M ephemeral |

### 5.1 A — Bitburner-style queues (the primitive adopted; hosting disputed)

Queues are the only primitive that natively expresses *transfer of ownership* producer → consumer, which
is what "scripts communicate" most often means in automation suites (job queues for a worker pool,
results flowing to one aggregator). Agent A's investigation proposed Core ownership: a
`ScriptQueueRegistry` mutated only on the game-owner thread via commands/queries, reusing
`PersistedScriptValue` as the item type, with peek/info as on-demand queries (the botnet-state
precedent). Its strengths are real: owner-thread serialization gives atomic dequeue, ordering unified
with the mailbox, and publication-boundary completion. Its costs are also real: blocking reads need a
new indefinite-wait primitive in the game loop (timed operations require a duration and stall while
paused — a queue read is not game time), every operation competes for the bounded mailbox and completes
at a tick boundary, and the full design is the largest of the three. **This spec adopts A's semantics
and API but hosts the registry in Scripting (§9), accepting A's dissent explicitly in §9.2.** If review
rejects Scripting ownership, §5.1's Core contracts are the fallback shape and the ScriptApi surface in
§7 is unchanged.

### 5.2 B — Topic pub/sub bus

A `nb.Messages` bus (`PublishAsync`/`Subscribe`/`NextAsync`, per-subscriber bounded inboxes with
drop-newest + counter) is implementable in Scripting with no Core involvement and fits the channel
precedent well. Rejected as the *v1 primitive* because: fan-out duplicates work-queue jobs to every
worker (the canonical suite pattern), late subscribers get nothing (no retained values in v1), and it
sits closest to the repo's thrice-stated anti-generic-bus position (AGENTS.md runtime rules, DECISIONS
##12, M8 spec §2.2) — coexistence is arguable (player-to-player only, never bridged to facts) but the
precedent risk is the highest of the three for capability queues already cover. If true broadcast need
is demonstrated later, topics can be layered as fan-out over internal per-subscriber queues without
changing the queue API (§14).

### 5.3 C — Shared blackboard (`nb.Shared`)

Session-global `(channel, key)` entries with monotonic versions, level-triggered `WaitForChangeAsync`,
and compare-and-swap `TrySetAsync`, owned by a Scripting store with an optional Core persistence port
mirroring `IScriptProcessPersistence`. This is the strongest design for *state* coordination (current
target, counters via CAS, done-flags) and is robust to process death/restart and late joiners. It is
deferred, not rejected, because its lossy coalescing makes it the wrong *messaging* primitive: a
consumer that must process every item (a job stream, a price feed) silently loses intermediate values
unless it builds CAS-append lists. Recommended as Phase 2 if playtesting shows state patterns dominate
(§14). Its investigator also established that naively sharing the existing per-process
`ScriptStorageDictionary` instance would break: capture would snapshot shared contents into every
launch record, and restore would rebuild separate dictionaries per process — silently un-sharing state
after the first load while corrupting the ##48 isolation guarantee meanwhile. Any shared store needs
its own bucket, which is why C is a separate feature, not a `Storage` tweak.

### 5.4 Variants rejected outright

- **Per-PID mailboxes** (`SendAsync(pid,…)`/`ReceiveAsync()`): PIDs are unstable across restart, so a
  stored PID goes stale after one load; dead/not-yet-started targets are the common case, not the edge
  case, and every policy for them (drop/error/block/persist) loses somewhere. Bitburner has no PID
  addressing either.
- **Numbered ports 1..N:** collides with server-port vocabulary; integers are meaningless channel
  names; the global count cap becomes a user-visible quota.
- **Per-host queues:** plausible later (fits the host/RAM model), but every call needs host resolution
  and cross-host coordinator patterns get awkward; global-first can grow a host-scoped form later
  because names are the identity and scope is additive.
- **Synchronous API / sync callbacks:** barred by NB1007/NB1008; callbacks would run subscriber code on
  the publisher's thread with unbounded CPU and cross-process exceptions.
- **Poll-only (Files + `SleepAsync`) as the answer:** it is today's status quo and the problem statement.

## 6. Design overview

```
script process A                ScriptService (singleton, Scripting)         script process B
────────────────                ────────────────────────────────────         ────────────────
await nb.Queues. ──► ScriptApiAdapter ──► ScriptQueueRegistry (lock) ◄── adapter ◄── await nb.Queues.
  TryWriteAsync()      normalize+clone      Dictionary<name, queue+waiters>      ReadAsync()
                                          ▲ changed only under this lock;
                                          │ waiters completed outside it
```

- `NullByte.ScriptApi` gains one sub-interface (`Queues`) and two DTO records; it stays
  dependency-free and gains no Core/Domain types.
- `NullByte.Scripting` gains the registry, an adapter, and a shared value codec extracted from
  `ScriptStorageDictionary` (§10). `ScriptService` owns one registry per session generation and hands
  it to each per-process adapter at launch, exactly as it already hands over `storage` and `launcher`.
- No new Core contracts, no Domain change, no save-format change, no Presentation surface in v1.

## 7. ScriptApi specification (`NullByte.ScriptApi`)

Following the sub-API pattern (DECISIONS ##44), `IScriptApi` gains:

```csharp
/// <summary>Named FIFO queues for inter-script communication (<c>nb.Queues</c>).</summary>
[RamCost(0.1)]
IScriptQueuesApi Queues { get; }
```

New file `NullByte.ScriptApi/ScriptQueuesApi.cs`:

```csharp
public interface IScriptQueuesApi
{
    /// <summary>
    /// Non-blocking write. Returns false — writing nothing — if the queue is full in.
    /// The value is normalized and deep-cloned before it is queued (see remarks on IScriptApi.Queues).
    /// </summary>
    [RamCost(0.1)]
    Task<bool> TryWriteAsync(string name, object? value);

    /// <summary>
    /// Reads the next value, waiting asynchronously until one is available.
    /// Each value is delivered to exactly one reader. Throws OperationCanceledException
    /// when the calling process is killed or the session is replaced.
    /// </summary>
    [RamCost(0.1)]
    Task<object?> ReadAsync(string name);

    /// <summary>
    /// Non-blocking read. Found is false iff the queue is empty (or does not exist);
    /// a stored null reads back as Found=true, Value=null.
    /// </summary>
    [RamCost(0.1)]
    Task<ScriptQueueReadResult> TryReadAsync(string name);

    /// <summary>
    /// The first queued value without removing it, or null if empty. Advisory only:
    /// another consumer may take the value before a following read.
    /// </summary>
    [RamCost(0.1)]
    Task<object?> PeekAsync(string name);

    /// <summary>Removes all queued values; returns how many were removed. Does not wake or fail readers.</summary>
    [RamCost(0.1)]
    Task<int> ClearAsync(string name);

    /// <summary>Count/capacity snapshot for one queue. Never creates the queue.</summary>
    [RamCost(0.1)]
    Task<ScriptQueueInfo> GetInfoAsync(string name);
}

public sealed record ScriptQueueReadResult(bool Found, object? Value);
public sealed record ScriptQueueInfo(string Name, int Count, int Capacity, bool IsEmpty, bool IsFull);
```

Notes:

- **Everything is `Task`-returning.** A synchronous queue API is impossible under NB1008 in subscriber
  loops and would force a second plumbing path; async uniformly matches every other effectful `nb.*`
  call and keeps the door open to Core-routing later without breaking script source. All methods are
  declared here, in the ScriptApi namespace, so NB1009 yield detection and RAM attribution apply.
- **No handle object in v1.** Bitburner's `getPortHandle` adds lifetime/staleness questions (adapters
  are pinned to a game at launch) for no capability gain over named methods. A handle can wrap this
  surface later without Core changes.
- **RAM costs are proposals** (0.1 per method, mirroring `Print`/`SleepAsync`; dedup is by containing
  type + method name per DECISIONS ##46), to be confirmed in review (§17 Q4).

### 7.1 Queue names

- 1–64 characters from `[A-Za-z0-9._-]`, case-sensitive (ordinal — the `Storage`-key and VFS-path
  precedents), must start with a letter or digit.
- Names beginning with the reserved prefix `nullbyte.` are rejected, keeping first-party channels
  collision-free for the future.
- Validation happens in the adapter *before* any registry mutation, and again defensively in the
  registry (the registry must not trust callers).
- A queue is created implicitly by the first write or by a blocking read (a waiter needs somewhere to
  wait). `TryRead`/`Peek`/`GetInfo`/`Clear` on a nonexistent name return empty results and **never
  create an entry** — otherwise probing trivially exhausts the distinct-queue cap.

### 7.2 Values

Exactly the `nb.Storage` algebra (DECISIONS ##48): `null`, `string`, `bool`, integrals (normalized as
in storage: smaller integral types → `int`; `ulong` above `long.MaxValue` rejected), finite
`float`/`double`/`decimal` → `double`, nested lists and string-keyed dictionaries of those, depth ≤ 32.
Numeric kinds are preserved across the queue (`int` unboxes back to `int`) because the same
normalization is reused. Values are deep-cloned on the way in; the stored clone is never aliased to
caller state. On read, the dequeued clone transfers to the single reader; `Peek` returns a fresh clone.

Queue-specific size caps (§12) are enforced during normalization, before mutation:
`invalid-queue-value` on unsupported type, non-finite real, cycle, excess depth, or exceeded size caps.

### 7.3 Errors

All rejections are `ScriptApiException` with stable codes, validated before any mutation:

| Code | Condition |
|---|---|
| `invalid-queue-name` | Null/empty/over-length name, illegal characters, non-alphanumeric start, reserved `nullbyte.` prefix |
| `invalid-queue-value` | Unsupported type, non-finite real, `ulong` overflow, cycle, depth > 32, node/string size caps exceeded |
| `queue-limit-exceeded` | Distinct-queue cap, total-item cap, or per-process/per-queue waiter cap reached |
| `script-queues-not-available` | Adapter composed without a registry (defensive; production `ScriptService` always injects one) |

Cancellation of the calling process surfaces as `OperationCanceledException`, matching every other
`nb.*` call. `TryWriteAsync` returning `false` (queue full) is a *result*, not an error — the
bool-style sub-API convention of DECISIONS ##44.

### 7.4 Usage

```csharp
// producer
await nb.Queues.TryWriteAsync("targets", hostname);

// generic worker pool — one consumer per item
while (true)
{
    var job = await nb.Queues.ReadAsync("targets");
    await nb.Server.HackAsync((string)job!, threads: 2);
}

// bounded wait via the poll idiom (no timeout parameter in v1)
var r = await nb.Queues.TryReadAsync("results");
if (!r.Found) await nb.SleepAsync(TimeSpan.FromSeconds(1));
```

`while (true) { await nb.Queues.ReadAsync(...); }` passes NB1009 (ScriptApi await = yield point) with
no analyzer change.

## 8. Semantics

### 8.1 Ordering and consumption

- Order within a queue is **registry-lock acquisition order** of successful `TryWrite` calls. Two
  producers racing from script threads: the winner is whoever's write is accepted first — the honest
  definition available once script threads (not the owner thread) serialize the operation, and the same
  caveat every concurrent `nb.*` submission already carries.
- Reads dequeue atomically under the lock: each value goes to **exactly one** reader. There is no
  peek-then-read atomicity across calls — another consumer may take the value in between. Docs steer
  consumers to `ReadAsync`/`TryReadAsync`; `Peek` is for monitoring/latest-value idioms.
- If readers are already waiting when a value is written, it is handed **directly to the
  longest-waiting reader** (FIFO waiter queue) and never enters the deque. Waiter fairness is by
  registration order.

### 8.2 Visibility

A completed `TryWriteAsync` is visible to every later queue operation from any script thread
(lock-release happens-before). There is no tick/publication-boundary delay and no coherence with
`GameState` snapshots: a compound read across the queue and a Core query can tear. This is identical
to today's `nb.Storage` visibility relative to queries and is safe because queue contents assert no
Domain invariants.

### 8.3 Capacity and backpressure

- Per-queue capacity **50** items (proposed, §12). `TryWriteAsync` at capacity returns `false` and
  writes nothing — no eviction, ever (Bitburner's evict-and-return is rejected in §2).
- Writes never block in v1, so a flooding producer throttles only itself via the `false` result (or its
  own `SleepAsync` loop). It cannot stall readers, the registry lock is held only for bounded
  dictionary/deque work, and normalization (the unbounded part) happens before the lock.
- Blocking write (wait-for-space) is deferred (§14); when added it must wake writers FIFO as space
  frees via reads/clear, symmetric to reader wakeup.

### 8.4 Blocking reads and cancellation

- `ReadAsync` on an empty queue registers a one-shot waiter carrying a
  `TaskCompletionSource<object?>` created with `RunContinuationsAsynchronously` (the `TimedOperation`
  precedent) — continuations never run inline on the writer's thread, and no subscriber code ever runs
  on another script's thread.
- Waiter registration and the empty-check happen atomically under the registry lock: no lost wakeup
  between a preceding `TryRead` returning empty and registering the wait.
- The waiter's task is linked to the **owning process's lifetime token**: kill/exit/session-replacement
  cancels it (`OperationCanceledException`), the waiter is unregistered under the lock, and its token
  registration is disposed on completion so cancelled waits cannot leak (a fire-and-forget script
  abandoning a `ReadAsync` must not accumulate TCSs — the per-process waiter cap in §12 is the backstop).
- Lifetime cancellation is terminal even if caught (DECISIONS ##11's rule, unchanged).
- `ClearAsync` does not wake or fail existing readers — they keep waiting for future writes. Documented,
  with a test pinning it (§15).
- **Pause/speed:** queue waits are **not game time**. A `ReadAsync` wakes on write even while the game
  is paused or at reduced speed, unlike `SleepAsync` whose docs explicitly promise pause awareness.
  This is a player-visible semantic and must be stated in the API remarks, contrasting the two waits.
  (Script code between awaits already runs while paused; only timed operations freeze.) If review
  requires pause-consistent delivery, that requirement forces the Core-owned design (§5.1/§17 Q1).

### 8.5 Identity

Queue identity is `(session, name)` only — no host, no owner process. Any script may write, read,
peek, or clear any queue at any time (§13). Queues with undrained items persist for the session even
after every writing script exits, bounded by the caps, and are removed whole on session replacement.

## 9. Architecture fit and the ownership decision

### 9.1 Recommended: Scripting-host registry

`ScriptQueueRegistry` lives in `NullByte.Scripting/Runtime/`, owned by the `ScriptService` singleton
and handed to each `ScriptApiAdapter` at launch (the slot `storage`/`launcher` already occupy in its
constructor). Rationale:

- Process infrastructure already lives there by decision: the process table and RAM reservations
  (DECISIONS ##43), ancestor lineage, and per-process storage dictionaries (##48) are in-memory
  Scripting state, deliberately kept out of Domain. Queues are the same category — coordination
  machinery between player processes, not gameplay world state. No money, server, file, or progression
  rule reads them.
- Ephemeral contents mean no save capture, so DECISIONS ##35's publication-boundary discipline (and the
  accepted storage capture-after-snapshot gap) simply does not apply.
- Blocking reads need no game-loop machinery: TCS waiters in the host complete from writer threads, the
  owner thread is never involved, never blocked, and never calls back into scripts (DECISIONS ##4/#5
  handler rules are untouched because no handler exists).
- Dependency rules are untouched: ScriptApi gains BCL-only types and references nothing; Scripting →
  Core is unchanged (the registry needs no Core types at all); no new project (AGENTS.md forbids one
  without a concrete dependency reason). Architecture tests should pass unmodified.

This requires a DECISIONS entry (§16) recording the classification: AGENTS.md's "all state changes go
through the Core game command pipeline" is scoped to *Domain/game* state, with process-infrastructure
state (##43/##48, now queues) the documented exception category. The entry must state the boundary
explicitly so the scoping cannot silently widen.

### 9.2 Dissent and fallback (Agent A, Core ownership)

Agent A's report recommends Core ownership and warns that a Scripting queue creates a "second
concurrency domain" reconciled against owner-thread ordering, with save capture inheriting the storage
race. Mitigations accepted in this draft: v1 is ephemeral (no capture, §11), ordering is defined as
lock-acquisition order and documented as such (§8.1), and no Terminal/UI surface exists yet (§14). If
review prefers Core ownership — because ordering must unify with the mailbox, because pause-consistent
delivery is required (§8.4), or because a future Terminal inspection command is anticipated — the
fallback is Agent A's design, with the *same* §7 ScriptApi surface:

- Core `ScriptQueueRegistry` owned by `Game`, constructed in `GameFactory.CreateGame` and injected into
  handlers (the `OperationRegistry`/`narrativeDeliveryQueue` precedents).
- Commands `WriteScriptQueueCommand`/`ReadScriptQueueCommand`/`ClearScriptQueueCommand` and queries
  `GetScriptQueueInfoQuery`/`PeekScriptQueueQuery` on `PersistedScriptValue`, handlers validate-before-
  mutate on the owner thread; peek/info never create queues.
- Blocking reads via a new owner-thread waiter registry beside `PendingCommandTracker` (completed only
  at the publication boundary; cancelled via owner-scoped operation cancellation; failed at shutdown per
  DECISIONS ##32), *not* via timed-operation polling.
- Effort L (full) / M (non-blocking slice). Persisting queues under this design additionally requires
  publication-boundary capture and a save-format decision (§11).

The choice is recorded as open decision Q1 (§17) precisely because it changes where tests and machinery
land, even though it does not change what scripts write.

### 9.3 Capability gating (DECISIONS ##51)

Core-routed ScriptApi calls are capability-authorised at the adapter boundary (##51). A Scripting-host
queue bypasses `IGameQueries`/actor policy exactly as `Print` and `Storage` do. Practical exposure is
nil in v1 — only launched processes receive an adapter, and launching already requires script
capability — but the bypass must be a recorded decision, not an accident. If review requires queues to
be capability-gated, that pushes toward the Core design (§9.2); see §17 Q5.

### 9.4 What must not happen

- No bridge from queues to `CommandContext.PublishFact`/`PublishEvent`, conditions, capabilities, or
  narrative delivery (DECISIONS ##12). Content can never depend on a queue name.
- No reuse of Core's internal `BroadcastStream<T>` (coalescing-1 views semantics; unbounded single-worker
  events; DECISIONS ##19 warns against generalising it). The registry implements its own small
  lock/deque/waiter structure.
- No Domain leakage: scripts receive cloned `object?` graphs only; Presentation sees nothing in v1.

## 10. Scripting host implementation (`NullByte.Scripting`)

Files to create/modify (implementation-time checklist, following the `ScriptPlayerApiAdapter` pattern):

| Piece | Location |
|---|---|
| `ScriptQueueRegistry` (+ per-queue state, waiter lists) | new `Runtime/ScriptQueueRegistry.cs` |
| Value codec extracted from `ScriptStorageDictionary` (`Normalize`/`Clone`, size counting) | new internal helper, e.g. `Runtime/ScriptValueCodec.cs`; `ScriptStorageDictionary` refactored onto it with **no behaviour change** (existing storage tests must pass unmodified — this is the slice's main regression risk) |
| `ScriptQueuesApiAdapter` | new `Adapters/ScriptQueuesApiAdapter.cs`; ctor takes `(registry, processToken/process, /* owner identity for waiter caps */)`; validates names, checks token before every call, maps registry rejections to `ScriptApiException` codes |
| `IScriptApi.Queues` property + `ScriptApiAdapter.Queues` | `NullByte.ScriptApi/IScriptApi.cs`, `Adapters/ScriptApiAdapter.cs` (property follows the `Storage` precedent: shallow cost on the property, per-method costs on the sub-interface) |
| Registry ownership/wiring | `Runtime/ScriptService.cs`: one registry per session generation, created beside the process table, passed at `StartCoreAsync`; cleared under `sessionGate` on session replacement (the same inside-lock discipline `SCRIPT_OUTPUT_SPECIFICATION.md` §6.2 uses for logs, so no process can be created into a registry about to be cleared); `Dispose` clears likewise |
| Test source runs | `NullByte.Scripting.Tests/Infrastructure/SourceScriptHost.cs` gets its own ephemeral registry per host run (mirroring its throwaway storage dictionary), so compiled-script tests can exercise queues end-to-end |

Registry operation rules (normative):

- Normalize + clone **before** taking the lock (writer thread); clone on peek under the lock (bounded
  by the item size caps); dequeue transfers the stored clone to the one reader.
- Complete waiter TCSs **after releasing the lock** (assignment under the lock decides ownership;
  `RunContinuationsAsynchronously` guarantees continuations never run inline regardless).
- Prune a queue entry when it is empty **and** has no waiters (Bitburner frees ports the same way);
  `GetInfo`/`Peek`/`TryRead`/`Clear` never create entries.
- All public registry methods are thread-safe and never throw for expected rejections — they return
  result codes the adapter maps (§7.3). Unexpected exceptions must not fault the *writer* script beyond
  the documented codes; registry bugs are host bugs, traced like output publishing.

## 11. Lifecycle and persistence

- **Ephemeral.** The registry lives and dies with the `ScriptService` session generation. Nothing is
  added to `GameSaveSnapshot`, `IScriptProcessPersistence`, launch records, or the save DTOs; no
  save-format bump and no migration. This mirrors Bitburner ("contents are reset on game restart") and
  NullByte's rule that execution state — locals, continuations, pending operations, PIDs (##11, ##23,
  ##48) — is never serialized. A restarted script re-runs from the top and re-produces; a value written
  before a save and unconsumed at save time is lost, and a producer that re-runs re-writes it. Exactly-
  once messaging across save/load is impossible in this model (as in Bitburner) and is not promised.
- **Process death.** Entries a dead process wrote remain for other consumers (bounded by caps; any
  script may `ClearAsync`). Only its outstanding waiters are cancelled/unregistered via its token.
  Nothing auto-cleans a dead writer's keys — there are no per-writer keys; suites reset queues by
  `ClearAsync` or by adopting a fresh name (e.g. versioned `"jobs-v2"`).
- **Session replacement / new game / prestige.** The registry is discarded wholesale inside
  `sessionGate` together with `KillAll`; pending waiters observe `OperationCanceledException`. Do not
  infer emptiness from the process table — `ScriptProcessManager` purges completed processes lazily,
  so the registry must be cleared explicitly on the existing session-changed path.
- **Interaction with `nb.Storage`:** orthogonal and complementary. Storage is the process-private stash
  that survives restart *with its process*; queues are the cross-process channel. The v1 pattern for
  durable coordination is unchanged: checkpoint progress in `Storage`, republish on restart. Making
  storage itself shared is explicitly rejected (§5.3).
- **Restart window honesty:** messages published between a save-load's sequential script restarts, or
  before a restarted receiver reaches its first queue call, follow normal queue rules (they queue up
  to capacity for a later `ReadAsync` — unlike pub/sub there is no "missed it" loss for *queued*
  values). Values are lost only at the load boundary itself, per above.

## 12. Bounds, isolation, and security

Trust model: NullByte scripts are the player's own code; the analyzers are guardrails, not a sandbox
(DECISIONS ##42). Scripts already hold strictly stronger powers (`KillAll`, writing any discovered
server's files, launching arbitrary scripts), so cross-script theft/clearing is a self-inflicted game
bug, equivalent to deleting another script's files today. Any process may use any queue; per-process
ACLs would defeat the feature and add actor-branching the architecture forbids in handlers (##6). The
real risks are resource-shaped; every bound below is *proposed* (§17 Q4) and violations reject with
`queue-limit-exceeded` (or `invalid-queue-value` for per-item caps) before mutation:

| Bound | Proposed value | Rationale |
|---|---|---|
| Items per queue | 50 | Bitburner-parity scale; `TryWrite` refusal is the signal |
| Distinct live queues | 256 | Prevents namespace spray; pruning empty queues reclaims slots |
| Total queued items (all queues) | 10,000 | Bounds aggregate cloned memory |
| Item size | ≤ 1,000 normalized nodes; ≤ 32,768 chars total string content; depth ≤ 32 (existing) | Depth alone does not bound breadth; counted during normalization, pre-lock |
| Waiters per queue | 64 | TCS memory hygiene |
| Waiters per process | 64 | Abandoned fire-and-forget awaits cannot accumulate unboundedly |

Values entering the registry are inert normalized data only — no code, delegates, or live objects — so
the sandbox posture (##42) is unchanged and no collectible assembly can be pinned by queued state
(foundationally: the registry stores only host-owned primitives; waiters hold TCSs and owner references
that die with their process).

## 13. Worked patterns (informative)

- **Generic worker pool:** coordinator `TryWrite`s hostnames to `"targets"`; N workers loop
  `ReadAsync` → hack → optionally `TryWrite` results to `"results"`. Each job reaches exactly one worker.
- **Completion signalling:** a batcher that launched workers (whose `HackAsync` results it cannot see)
  has each worker `TryWrite("done", pid)`; the batcher counts `ReadAsync`s. (Bitburner's port-per-PID
  idiom, simplified to one named queue.)
- **Latest-value mailbox:** a publisher `Clear`s then writes; a consumer `Peek`s. Works, but consumers
  needing *every* update should use `ReadAsync`; latest-value state is the deferred blackboard's (§5.3)
  home ground.
- **Timeout pattern (v1 idiom):** race `TryReadAsync` against `SleepAsync` in a loop (shown in §7.4);
  there is deliberately no timeout parameter — a game-time timeout would need timed operations, a
  wall-clock one would fight pause semantics.

## 14. Deferred / future work

- **Blocking writes** (`WriteAsync` waiting for space, FIFO writer wakeup) — needs waiter symmetry in
  the registry; API can be added without breaking v1 scripts.
- **Persisted queues** — save-format decision (optional-field bomb-proofing per the ##48 precedent vs.
  publication-boundary capture per DECISIONS ##35/§9.2); requires the ownership ruling first.
- **Shared blackboard (`nb.Shared`)** — Agent C's design (versioned keys, CAS, level-triggered waits)
  as Phase 2 for coordinator-state patterns.
- **Pub/sub topics** — Agent B's design as fan-out over internal per-subscriber queues, only if
  broadcast-to-every-consumer need is demonstrated; would need its own DECISIONS entry against ##12.
- **Terminal/WPF inspection** (`queues` command/page) — needs a Core read port; out of v1 (§9.2).
- **Per-host queue scoping**, queue **handles**, **wait-for-data** signalling distinct from `ReadAsync`,
  and per-queue configurable capacity.

## 15. Test plan

Conventions: names follow `MethodName_StateUnderTest_ExpectedBehavior`; reusable setup stays in each
project's `Infrastructure/`; deterministic synchronization only (TCS gates/barriers, existing harness
patterns — no wall-clock sleeps). Owner layer is `NullByte.Scripting`, so tests land mainly there.

**`NullByte.Scripting.Tests`**

- Registry unit tests (`Runtime/ScriptQueueRegistryTests.cs`): FIFO order across many writes;
  exactly-once delivery with concurrent readers (barrier-started, each item received by exactly one);
  FIFO waiter wakeup (first registered reader gets first item); handoff-to-waiter bypasses the deque;
  `TryWrite` at capacity returns false with the queue unchanged; clear-work semantics (clear does not
  wake/fail readers — pinned); unknown-name operations return empty without creating entries (registry
  count unchanged); pruning when empty + waiterless; normalization parity with storage (int/long/double
  kinds preserved, cycle/depth/non-finite/oversize rejected with `invalid-queue-value`); clone isolation
  both directions (writer mutates after write; reader mutates received value — queue unaffected);
  name validation incl. reserved prefix; cap rejections (distinct queues, total items, waiter caps)
  leave state unchanged.
- Cancellation/lifecycle: waiter completes `OperationCanceledException` on process-token cancel and is
  unregistered; kill-while-blocked end-to-end via `ScriptService` (process terminates, no hung cleanup);
  session replacement clears the registry and cancels waiters; abandoned `ReadAsync` tasks do not leak
  registrations past the per-process cap.
- Adapter/API tests: rejection-code mapping; token checked before registry access; RAM attribution and
  analyzer behaviour via `ScriptCompilerTests` (a `nb.Queues`-only script costs base + stated method
  costs; `while (true) { await nb.Queues.ReadAsync(...); }` produces **no** NB1009, while a
  `while (true) { nb.Queues.TryReadAsync(...); }` poll without await does).
- Integration (`ScriptServiceTests` world harness, two real file-based processes): producer/consumer
  across hosts; `RunAsync`-launched child consuming parent-written items; save/load restart starts with
  empty queues while private `Storage` is restored (pinning §11); the extracted value codec keeps all
  existing `ScriptStorageDictionaryTests` passing unmodified.

**No new tests** in `NullByte.Core.Tests` / `NullByte.Infrastructure.Tests` / `NullByte.Domain.Tests` /
`NullByte.Presentation.Tests` under the recommended hosting (no surface there). **Architecture.Tests**
must pass unmodified (no new dependency edges). *If the §9.2 Core fallback is chosen instead, this
section is rewritten:* Core handler/waiter tests (incl. the paused-clock wakeup test that distinguishes
a waiter registry from timed-op polling), shutdown rejection of waiters, and persistence tests if
queues are persisted.

## 16. Implementation slices and documentation

1. **Value codec extraction** (no behaviour change) + existing storage tests green. *Risk-isolating
   slice; land first.*
2. **ScriptApi + registry + adapter + wiring**: `IScriptQueuesApi`/DTOs, `ScriptQueueRegistry`,
   `ScriptQueuesApiAdapter`, `ScriptService`/`SourceScriptHost` plumbing, bounds and codes (§7, §10, §12).
   Registry/adapter/compiler tests (§15).
3. **Integration + lifecycle hardening**: two-process `ScriptService` tests, kill/session/restart
   semantics (§11, §15).
4. **Documentation pass** (below).

Documentation updates with implementation:

- `DECISIONS.md`: new entry **##53** — named FIFO queues for inter-script communication; Scripting-host
  ownership and the Domain-state scoping of the command-pipeline rule; ephemeral persistence; no bridge
  to facts; capability-gating stance (§9.3).
- `ARCHITECTURE.md`: scripting section (queue registry as a named pipeline exception alongside storage
  and the process table).
- `CODEBASE.md`: ScriptApi method list, new Scripting runtime/adapter files.
- `NullByte.ScriptApi` XML docs per §7, including the pause-semantics contrast with `SleepAsync` (§8.4)
  and the `Storage` doc pointer distinguishing process-private from shared queue data.
- Game Design Document API table (§4.6): add the queue methods.
- Journal/guide content: check whether script-API guidance entries enumerate sub-APIs; update only if
  they do (capability-filtered guide, DECISIONS ##51/#52).

## 17. Open decisions (review gate)

| # | Decision | Recommended default |
|---|---|---|
| Q1 | **Ownership/home of mutable queue state:** Scripting host (§9.1) vs. Core registry + waiter primitive (§9.2) | Scripting host, with the ##53 scoping entry; Core only if review requires mailbox-unified ordering, pause-consistent delivery, or a near-term Terminal surface |
| Q2 | **Persistence:** ephemeral (Bitburner parity) vs. persisted queues | Ephemeral in v1 |
| Q3 | **Blocking writes in v1** | No — `TryWriteAsync` + poll idiom; blocking read only |
| Q4 | **Bound numbers and RAM costs** (§12 table; 0.1 GB/method) | As proposed; tune in review with rationale recorded |
| Q5 | **Capability gating:** follow the `Print`/`Storage` precedent (ungated host facility) vs. require a capability (forces §9.2 discussion) | Ungated, recorded in ##53 |
| Q6 | **Pause semantics:** waits ignore pause/speed (host TCS) vs. require game-time-consistent delivery | Ignore pause (documented §8.4); consistency requirement flips Q1 to Core |
| Q7 | Reserved `nullbyte.` name prefix now, or only when first-party queues exist | Reserve now (one-line validation, no migration cost later) |

Implementation should not start until Q1 (and preferably Q5/Q6, which usually decide Q1) are answered
and recorded; Q2–Q4 and Q7 can be settled in the same review.

## 18. Acceptance criteria

- [ ] `await nb.Queues.TryWriteAsync(name, value)` delivers a normalized deep clone to exactly one
      consumer, FIFO, across processes and hosts; `false` (and no mutation) at capacity.
- [ ] `ReadAsync` wakes the longest-waiting reader on write, works while paused (per §8.4), and throws
      `OperationCanceledException` when its process is killed or the session is replaced.
- [ ] `TryRead` distinguishes empty from a stored `null`; `Peek` is advisory and cloned; `Clear`
      returns the removed count and neither wakes nor fails readers; `GetInfo` never creates a queue.
- [ ] Invalid names/values and every §12 cap reject with the §7.3 codes and zero mutation; validation
      runs in adapter and registry.
- [ ] Queues are session-global and ephemeral: cleared on session replacement, empty after save/load
      restart (private `Storage` still restored), absent from the save format entirely.
- [ ] No Domain, Core-pipeline, tick-loop, or save-format changes; `Architecture.Tests` pass unmodified;
      no queue path references facts/progression/narrative (##12).
- [ ] RAM costs per §7 are charged (compiler test) and `while (true) await ReadAsync` passes NB1009.
- [ ] Extracted value codec (§10) changes no existing storage behaviour: existing
      `ScriptStorageDictionaryTests` pass unmodified.
- [ ] Tests per §15 (registry, adapter, compiler, two-process integration, lifecycle) pass; full
      solution build/format/test suite green.
- [ ] Documentation per §16 updated in the same change set (`wiki/` never edited by hand); DECISIONS
      ##53 records Q1/Q5/Q6 rulings.

## Appendix — investigation provenance

This spec consolidates three parallel investigations commissioned to compare Bitburner-style ports
(A), a pub/sub topic bus (B), and shared-storage/blackboard designs (C) against NullByte's verified
architecture (scripting host, owner-thread pipeline, DECISIONS ##43/##48 precedents, the NB1007–NB1009
analyzer rules, and save-format discipline). Each investigated the code (`NullByte.ScriptApi`,
`NullByte.Scripting`, `NullByte.Core`, persistence) and Bitburner's upstream docs/source independently.
§5 records their designs and the synthesis; §9.2 preserves the ports investigation's Core-ownership
dissent in implementable form so review can adopt it without re-investigating.

**Revision notes**

- **v0.1 (2026-12-15):** Initial draft. Adopts named FIFO queues (A's semantics) with Scripting-host
  ownership (B/C's hosting technique) as the recommended v1; pub/sub deferred (§5.2), blackboard
  deferred to Phase 2 (§5.3); ownership/persistence/gating forks recorded as review-gate decisions (§17).
