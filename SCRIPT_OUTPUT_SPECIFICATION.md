# NullByte Script Process Output — Specification

**Status:** Draft v0.4 — architecture review applied (§18); for review before implementation
**Date:** 2026-12-13

This document specifies per-script-process output for the C# scripting runtime: `nb.Print` writes to the
owning process's retained log, and a new `nb.TPrint` writes to the terminal transcript (as `Print` does
today). The process log is viewable three ways: a new terminal `tail <pid>` command, the builtin editor's
Output panel, and a GUI Process Logs page reached from the workspace menu.

Decisions already taken (2026-12-13): all three viewing surfaces are in scope; retention is session-only
and bounded; `TPrint` is terminal-only and is **not** recorded in the process log; the method is named
`TPrint` (PascalCase, consistent with the rest of `IScriptApi`).

Related documents: `ARCHITECTURE.md` (scripting boundary), `CODEBASE.md` (ScriptApi, terminal commands and editor), `EDITOR_SPECIFICATION.md` (historical Output-panel design), and `DECISIONS.md` ## 41–49 (scripting). The implemented `IScriptApi` contract and `Version0_8` reference branch are the sources to consult when verifying existing API names; this proposal does not rely on the retired Game Design Document.

---

## 1. Purpose

Long-running background scripts currently flood the terminal with every `Print`, interleaved with the
player's own commands and with each other, and there is no way to inspect what a specific process said.
This spec gives each launched script process its own output log (the model Bitburner players know as
`print` vs `tprint` + `tail`), while keeping an explicit escape hatch — `TPrint` — for output the player
genuinely wants in the terminal.

In scope: the `Print`/`TPrint` channel split, bounded per-process log retention in the scripting host,
the Core port changes that carry it, terminal `tail`, editor Output routing (with a bounded Output
sheet), and the GUI Process Logs page with its menu entry.

Out of scope for v1: `tail -f` follow mode; a script-facing log-read API (§11); persisting logs in saves
(§6).

## 2. Current state (verified in code, 2026-12-13)

There is exactly one output path today, and it ends in the terminal transcript:

```
nb.Print(x) → ScriptApiAdapter.Print          (cancellation check; value?.ToString() ?? "")
            → Action<string> print callback    (wired in `ScriptService.StartCoreAsync`)
            → ScriptService.PublishOutput(pid, line) → IScriptLauncher.ProcessOutput event
            → App.xaml.cs handler appends TerminalOutputEntry(line, TerminalOutputKind.Script)
```

Facts that shape the design:

- `Print` bypasses the Core command pipeline: `IScriptApi`'s own docs list print callbacks (with direct
  snapshot reads and the in-memory process table) as the exceptions to "route gameplay calls through the
  same Core command/query pipeline". The channel split stays in the scripting host the same way; no
  game-owner-thread, Domain, or command-machinery involvement.
- `IScriptLauncher.ProcessOutput` is `Action<int, string>` — pid + raw line, **no channel**. Every
  subscriber receives every `Print` from every process.
- `ScriptProcess` holds pid/filename/host/args/threads/RAM/state/cancellation — **no output storage**.
  `ScriptProcessManager.RemoveCompleted()` runs at the start of each launch and deletes finished
  processes, after which even their `ScriptProcessInfo` is gone.
- `IScriptLauncher.ProcessesRunning(hostname)` returns running processes only; terminal `ps` and
  `nb.PsAsync` mirror it (filename/PID/threads/state/args).
- `ScriptProcess.State` changes through one compare-exchange choke point (`TrySetState`). `Kill`/`KillAll`
  flip it to `Killed` **immediately**, before the execution has unwound and before `ProcessKilled` is
  raised, and `ProcessesRunning` lists `Running` processes only. PIDs are allocated monotonically for the
  lifetime of the service and are **not** reset by session replacement. `OnSessionChanged` kills under
  `sessionGate`, the lock `StartCoreAsync` holds while it creates a process.
- The editor subscribes to Started/Completed/Failed/Killed/Terminated but **not** output; the comment on
  `EditorWorkspaceViewModel.OutputLines` reads "Script Print output lives in the Workspace terminal
  instead." Only failures reach its Output panel.
- Process failure lines are appended to the terminal (App) and the editor Output panel today and stay so.
- Saves keep launch records, including the process-local `nb.Storage` contents
  (`IScriptProcessPersistence`, DECISIONS ## 48); a loaded script restarts from the top under a **new
  PID** with its storage restored. Storage is the script's persistence channel; logs are execution state
  and are never persisted (§6).
- The GDD API table (§4.6) already lists `Print`/`Tprint`; the legacy `Version0_8` branch implemented
  only terminal-bound `Print`. No authored starter scripts in `Content/` use `Print`.

## 3. New semantics

| Call | Destination | In process log? | In terminal transcript? |
|---|---|---|---|
| `nb.Print(x)` | Owning process's retained log | Yes | No |
| `nb.TPrint(x)` | Terminal transcript (`TerminalOutputKind.Script`) | No | Yes |
| Process failure (exception) | Terminal + editor Output (unchanged) | No (message kept on the summary, §5) | Yes |

Both methods otherwise keep today's contract: `void M(object? value)`; `value?.ToString()`, empty line
for null; cancellation checked **before** writing (throws `OperationCanceledException`); synchronous; no
`await`. `ScriptService.PublishOutput`'s per-handler exception isolation (`TraceError`, never fault the
script) is preserved for both channels.

**Entry semantics.** Every `Print` call is exactly one log **entry**, whatever the text contains. A value
with embedded newlines is stored, numbered and counted (against the retention cap and `tail -n`) as a
single entry, and viewers render its line breaks (continuation lines are indented under the entry's
timestamp). Entries are never split or merged. `value?.ToString()` is the only formatting: a collection
prints its `ToString()` (a `List<int>` shows its type name), so scripts format their own output (for
example with `string.Join`). Richer value formatting is deliberately not part of v1.

**Timestamps.** Every entry records when it was appended, as a `DateTimeOffset` read from an injected
`TimeProvider` (wall-clock UTC; the log is in memory only, so there is no save-compatibility concern). The
timestamp is captured inside the log's lock together with the sequence number and is clamped to be
non-decreasing within one log, so a clock adjustment can never reorder what the player sees. No game-time
abstraction was found in Core during review; if one exists or is added, only the provider changes.
`Terminal` output is not timestamped here (the terminal transcript is unchanged), although the event still
carries the time it was raised.

**`TPrint` is not throttled.** The game applies no cap or rate limit to `TPrint`. A script that floods the
terminal with it is the player's responsibility, exactly as `Print` was before this change; the terminal
transcript's own behaviour is unchanged.

## 4. ScriptApi (`NullByte.ScriptApi/IScriptApi.cs`)

- `Print(object?)` — unchanged signature and `[RamCost(0.1)]`. Documentation updated: *"Writes a line to
  this process's log (see `tail`, the editor Output panel, and the Process Logs page). Does not appear
  in the terminal."*
- New `TPrint(object?)` — `[RamCost(0.1)]`. Documentation: *"Writes a line to the terminal transcript.
  Not recorded in this process's log."*
- RAM accounting needs no analyzer change: `ScriptRamAnalyzer` counts distinct `[RamCost]` methods by
  containing type + method name, so a script using both pays 0.1 + 0.1 GB (per thread, × launch threads).
  Existing Print-only scripts keep their current cost.
- The `RunAsync` documentation sentence claiming a child's output *"goes to the same terminal output as
  this script"* is rewritten: a child process has its **own** log; its `TPrint` lines go to the terminal.
- Adding `TPrint` to `IScriptApi` is a compile-forced change for every implementer. The production
  implementer is `ScriptApiAdapter` (the test-only `SourceScriptHost` builds on it); `ScriptCompiler`,
  `ScriptRunner` and `ScriptRamAnalyzer` only reference the interface and `[RamCost]` metadata.
  Implementation checklist: (a) confirm by compiling that no test double implements `IScriptApi`;
  (b) check whether the editor's completion/signature-help data is reflected from `IScriptApi` or
  maintained by hand, and add `TPrint` where it is maintained by hand; (c) update any remaining API documentation references to use the canonical `TPrint` spelling (§15).

## 5. Core contract (`NullByte.Core/Scripting`)

Output **events** stay on `IScriptLauncher` (the App handler already subscribes there). **Reading**
retained logs is a separate read-side port, following the precedent of `IScriptProcessPersistence`
(`ScriptService` implements both; DI resolves each interface). This keeps the launch/management port
from widening, keeps its fakes small, and means the script-facing `ChildLauncher` cannot expose log reads
by accident (§11).

```csharp
public enum ScriptOutputKind { Log, Terminal }

// Sequence: 1-based per-process entry number for Log entries (assigned under the log's lock, §6.2);
// 0 for Terminal output, which is never stored. Timestamp: see §3.
public sealed record ScriptProcessOutputInfo(
    int Pid, ScriptOutputKind Kind, string Text, long Sequence, DateTimeOffset Timestamp);

public sealed record ScriptProcessLogSummary(
    ScriptProcessInfo Process,   // State is live: never ahead of or behind `ps` (§6.2)
    int RetainedLines,
    int DroppedLines,
    long LastSequence,           // 0 until the process first prints
    int? ParentPid,              // nearest launching process; null when the player launched it
    string? FailureMessage);     // set when the process failed, else null

public sealed record ScriptLogEntry(long Sequence, DateTimeOffset Timestamp, string Text);

public sealed record ScriptProcessLogSnapshot(
    ScriptProcessLogSummary Summary,
    IReadOnlyList<ScriptLogEntry> Entries);   // ascending Sequence

public interface IScriptProcessLogs
{
    /// Raised after the whole store was cleared (session replacement). No payload.
    event Action? LogsCleared;

    /// Retained entries with Sequence > afterSequence (0 = all retained); null for an unknown or pruned pid.
    ScriptProcessLogSnapshot? GetProcessLog(int pid, long afterSequence = 0);

    /// Summaries only (no lines) of every retained process across all hosts, running and finished.
    IReadOnlyList<ScriptProcessLogSummary> RetainedProcessLogs();
}
```

- `IScriptLauncher.ProcessOutput` changes from `Action<int, string>` to `Action<ScriptProcessOutputInfo>`.
  Every implementation is updated in the same change: `ScriptService` and its `ChildLauncher` forwarder,
  `NullScriptLauncher` (Core), `FakeScriptLauncher` (Presentation.Tests), and the stubs in Core/Scripting
  tests.
- `IScriptProcessLogs` members are synchronous and thread-safe (same calling discipline as
  `ProcessesRunning`/`Kill`: callable from the terminal thread and the UI while script threads publish) and
  never touch the game-owner thread. `ScriptService` implements it; `ChildLauncher` does **not**.
  `NullScriptProcessLogs` (Core, beside `NullScriptLauncher`) returns null/empty, so `tail` in a
  scripting-less session reports scripting as unavailable, consistent with `run`. Presentation.Tests gets a
  `FakeScriptProcessLogs`.
- **Events are signals; reads are authoritative.** A `Log` event is raised after the append and outside the
  store lock, so events of one pid can arrive out of order, and a reader that reads after subscribing can
  receive events for lines it has already read. Consumers therefore never rely on arrival order or on
  event text for `Log` lines. Normative reader recipe (editor and GUI page): **subscribe first**, then
  read with a per-pid cursor, then on every event read `GetProcessLog(pid, cursor)` and advance the cursor
  to the last entry's sequence. A first entry whose `Sequence` is greater than `cursor + 1` tells the reader
  that entries were discarded in between.
- `Terminal` events carry the text (they are not stored); `Sequence` is 0.
- `ParentPid` is the last of the process's ancestor PIDs, which `ScriptProcess` already keeps even after the
  ancestors have finished; the pid may no longer be retained, and is shown as a number regardless.
- Naming is open to review during implementation; the shapes and the event/read contract are normative.

## 6. Scripting host (`NullByte.Scripting`)

### 6.1 Adapter

`ScriptApiAdapter`'s single `Action<string> print` constructor parameter becomes one typed callback,
`Action<ScriptOutputKind, string> output`, keeping append-then-publish ordering in a single place in
`ScriptService`. `Print` reports `Log`; `TPrint` reports `Terminal`. There are exactly two production
construction sites (`ScriptService`, and the test-only `SourceScriptHost`).

### 6.2 Log store

Each process owns a **`ScriptProcessLog`**: a strings-only object (immutable identity copied from
`ScriptProcessInfo`, a mirrored state, an optional failure message, a bounded ring buffer, a sequence
counter, the dropped-line count, a `Detached` flag and its own lock). It holds no `Task`, token source or
assembly reference, so retaining it cannot pin a collectible assembly load context (DECISIONS ## 46 removed
finished processes promptly for exactly that reason). A `ScriptProcessLogStore`, owned by `ScriptService`,
keys the logs by PID and applies retention.

- **Created at launch.** `ScriptProcessManager.Create` creates the log inside the same `sessionGate`
  section as the process, so a running process that has not printed has an *empty* log (`tail` says "no log
  output"), which is different from an unknown pid. The adapter's output callback closes over the
  `ScriptProcessLog` object, not over the pid, so a write never depends on a store lookup.
- **State mirror.** `ScriptProcess.TrySetState` is the single choke point for state changes and mirrors
  every transition into the log (including `Killed` at `Kill()` time). `Summary.Process.State` therefore
  agrees with `ps` and with the Kill-button logic at all times. The failure message is stored together
  with the `Failed` transition. Finalisation (state plus failure message) **happens before** the
  corresponding `ProcessCompleted`/`ProcessFailed`/`ProcessKilled` event is raised, so a handler that
  calls `GetProcessLog` sees the final state.
- **Finished.** A log becomes *finished* when its process leaves `Running`; finish order is recorded.
- **Parent.** `ParentPid` is taken from the process's ancestor list when the log is created.
- **Entry cap:** 1,000 retained entries per process (one entry per `Print` call, §3); oldest entries are
  dropped and counted in `DroppedLines`. **Entry length cap:** 2,000 characters (embedded newlines
  included); longer entries are truncated with a trailing `…`. Both caps bound
  memory (worst case about 4 MB of UTF-16 per log); an entry-count cap alone does not, because one `Print`
  of a huge string would be retained whole. The terminal channel is unchanged by the length cap.
  *(Proposed values; tune in review.)*
- **Finished retention:** at most 20 finished logs are kept; the oldest *finished* (by finish order) are
  pruned first. Running processes are never pruned. *(Proposed.)* The number of running logs is bounded by
  host RAM, so the store as a whole is bounded.
- **Ordering:** the sequence number and timestamp are assigned and the entry appended inside the log's lock (so
  per-process lines are in store order even with parallel continuations); the `Log` event is raised after
  the lock is released and carries that sequence (§5 for the consumer rules).
- **Session replacement:** `OnSessionChanged` clears the store **inside `sessionGate`** (the lock under
  which `StartCoreAsync` checks `ReferenceEquals(game, session.Current)` and creates the process), so no
  process can be created into a store that is about to be cleared. Clearing marks every log `Detached`:
  appends from old-session processes that are still unwinding (`KillAll` has already flipped them to
  `Killed`; `Print` stops them only once the token is cancelled) are dropped and raise **no** events,
  `Terminal` events included, so a late `TPrint` of the old session never reaches the new session's
  terminal. `LogsCleared` is raised after the clear, outside the lock. `Dispose` clears the store the same
  way. Retained logs never leak across game sessions.
- **Persistence:** none. `CaptureProcesses`/`IScriptProcessPersistence` are unchanged; a script restarted
  from a save gets a new PID and an empty log (its `nb.Storage` is restored; its log is not), and
  `ProcessRestartAttempted` reporting is unchanged.

### 6.3 Publishing

`PublishOutput` raises the typed event on the caller's (script execution) thread, as today, with the
per-handler exception isolation unchanged. `TPrint` (Terminal kind) never touches the store; both kinds are
suppressed for a `Detached` log.

The output path never faults a script. The append (including the clock read) runs inside a try/catch: if
it throws, the exception is traced (`TraceError`), no event is raised for that entry because nothing was
stored, and the script continues. Cancellation remains the only exception `Print`/`TPrint` throw.

## 7. Terminal: `tail` (`NullByte.Core/Terminal/Commands/Scripts.cs`)

Registered alongside `run`/`mem`/`free`/`ps`/`kill`/`killall`; it takes an `IScriptProcessLogs`:

- Syntax: `tail <pid> [-n <count>]` — default **last 50 entries** (dumping all 1,000 retained lines would
  flood the transcript, which is the problem this feature removes); `-n` shows the last *count*, clamped to
  the retained lines. A missing, zero, negative or non-numeric count prints the usage text.
- PID is the lookup key (service-lifetime-unique, global across hosts). This is deliberate: filename-based
  lookup is ambiguous when the same file runs with different args, and `kill <pid>` already establishes
  pid-addressed process tooling.
- Output, in order: a header line `Log for PID 12 (tools/farm.cx on n00dles, Completed, started by PID 7):` (state is live, so a
  running process says `Running`; `started by` appears only for script-launched processes); a **leading** `… N earlier lines discarded` when `DroppedLines > 0`;
  a leading `… N earlier retained lines not shown (use -n)` when the window hides retained lines; then the
  entries, each prefixed with its local time `HH:mm:ss` (continuation lines of a multi-line entry are
  indented to align); then, for a failed process, `Failed: <message>`. `Process 12 has no log output.` for an
  empty log; System-kind `No retained process with PID 12.` for unknown/pruned pids; invalid pid mirrors
  `kill` (`Not a valid pid: […]`).
- PID completion from retained processes is a nice-to-have using the existing completer infrastructure.
- `tail -f` is deferred (§11): the dispatcher is synchronous, and follow mode needs a session-level
  subscription design.

## 8. Editor Output panel (`EditorWorkspaceViewModel`)

- Subscribe to the typed `ProcessOutput` and to `IScriptProcessLogs.LogsCleared` (unsubscribe on dispose
  like the existing lifecycle handlers). The editor already treats the launcher as the source of truth
  (`SyncRunningState` rebuilds from `ProcessesRunning` instead of trusting incremental events); output
  follows the same principle (§5 reader recipe).
- A `Log` event is only a **signal**: the handler marks the pid dirty and, if no drain is queued, posts one
  drain through `RunOnDispatcher`, so a chatty script costs one UI turn per dispatcher cycle rather than
  one per line. The drain runs on the dispatcher thread and, for each dirty pid, calls
  `GetProcessLog(pid, cursor)`. It appends the new lines only when the log's `Summary.Process`
  (hostname + filename) matches an open script document (the predicate `SyncRunningState` uses for
  Run/Stop), prefixed `[{pid} {HH:mm:ss}] ` so interleaved processes stay distinguishable. The matching decision is
  made on the dispatcher thread from the store's process identity, never from a pid-to-document map kept
  by event handlers, which could lag the first lines of a freshly started process.
- A pid that does not match is remembered with its cursor at `LastSequence`, so it is not re-read on every
  signal; per-pid cursors are dropped on `LogsCleared` and on dispose.
- On editor Run, select the Output tab and expand the panel (mirroring how run failures surface), so
  output appears where the script was launched.
- `TPrint` lines are **not** appended here — the channel split is identical in every surface. Existing
  editor messages (Running/Killing/failed) are unchanged; the `OutputLines` summary comment is updated.
- `ClearOutput` clears the panel sheet only; the stored log (and `tail`) is unaffected.
- **`OutputLines` becomes bounded** (2,000 lines, oldest dropped). It was unbounded while it only carried
  run/save/failure messages; once a script can feed it, an unbounded sheet is a memory and rendering
  hazard (the log store's 1,000-line cap protects nothing if the sheet itself never drops lines).

## 9. GUI Process Logs page (Presentation)

Follows the Botnet/CloudServers page pattern:

- `WorkspaceMenuViewModel`: new `ShowProcessLogs` `[RelayCommand]` and `ProcessLogsRequested` event;
  a **Process Logs** button in the workspace menu alongside Botnet/Cloud Servers.
- `WorkspaceViewModel`: subscribes and sets `MainContent` to the page view model — the same
  event + content-switch wiring as `BotnetRequested`/`ShowBotnet`.
- New files in the feature folders (`ViewModels/Workspace/ProcessLogsViewModel.cs`,
  `Views/Workspace/ProcessLogsView.xaml`), mapped through the shared data-template resources. The view
  model is a DI singleton registered in `App.xaml.cs` (like Botnet), so its subscriptions live for the
  session.
- Page contents: a list of retained processes (PID, filename, hostname, state, threads, line count /
  discarded indicator, started-by PID, failure message when failed), newest first, built from `RetainedProcessLogs()`
  summaries (no line payloads); selecting one loads that process's lines with `GetProcessLog` and shows
  them in a read-only monospace list with a timestamp column (multi-line entries keep their line breaks).
- Live updates follow the §5 reader recipe: the view model subscribes **before** its first read, treats
  `ProcessOutput` and the lifecycle events as signals, coalesces them into one dispatcher drain, and reads
  new lines of the selected process by cursor, so lines are neither duplicated nor lost between the
  initial read and the first event. Summaries are re-read on lifecycle signals and at most once per drain.
- **Kill** is enabled when the selected summary's `Process.State` is `Running` (`IScriptLauncher.Kill`);
  because the mirrored state flips at `Kill()` time, the button cannot offer a kill that `ps` would refuse.
  Empty-state text when nothing is retained. `LogsCleared` empties the list and the selection (the
  launcher port has no session event of its own, and the order of `IGameSession.Changed` subscribers is
  not defined, so the view model must not infer a clear from that event).

### 9.1 Layout (chosen mockup: split view)

Mockups: https://claude.ai/artifact/SDc9UuKxeQpPWNEsXL8S3V (A: split view; A2 empty state; A3 failed
process; A4 long entries and scrolled-up log). Items marked *(proposed)* are not visible decisions yet.

- **Page header:** title on the left, counts on the right (`N running · M retained · K failed`).
- **Left pane (about 380 px):** one row per retained process, newest first. Line 1: PID, filename, state
  chip. Line 2: host, thread count, and `by PID n` for script-launched processes. Line 3: entry count, plus
  `· N dropped` when `DroppedLines > 0`. The selected row has an accent edge. Footer: `Finished logs: n of
  20 kept.`
- **Right pane header:** `PID · filename`, then host, live state and `started by terminal` / `started by
  PID n`; the **Kill** button sits on the right and is disabled unless the state is `Running`.
- **Failure banner:** for a failed process, a banner under the header shows `Failed: <FailureMessage>`.
- **Log area:** monospace; a timestamp column (`HH:mm:ss`, local time) and the entry text. Multi-line
  entries keep their line breaks; a leading `… N earlier entries discarded` marker appears when
  `DroppedLines > 0`; entries cut at the length cap end with `…`. Footer: entry count, time of the last
  entry or finish time, and a live/finished indicator.
- **Follow behaviour** *(proposed)*: the view follows the newest entry while scrolled to the bottom. When
  the player scrolls up, following stops and a `↓ N new entries — jump to latest` button appears; the
  view model exposes the following state and the pending-entry count.
- **Selection** *(proposed)*: the newest running process is selected when the page first opens; if the
  selected log is pruned or cleared, the selection resets to the empty state.
- **Empty states:** with nothing retained, the left pane explains that `nb.Print` output is kept here and
  names `run <file>` and the editor Run button; the right pane says `Select a process to see its log.`

## 10. App wiring (`App.xaml.cs`)

The existing output handler now appends to the terminal **only when `Kind == Terminal`** (still
`TerminalOutputKind.Script`); Log-kind events are ignored there. The failure handler, restart handler,
and disposal unsubscription are unchanged in shape. `ScriptService` is registered as
`IScriptProcessLogs` next to its existing `IScriptLauncher` and `IScriptProcessPersistence`
registrations (and `NullScriptProcessLogs` where scripting is not composed).

## 11. Deferred / future work

- `tail -f` follow mode in the terminal.
- A script-facing read API (`nb.GetProcessLog(pid)`-style). `ChildLauncher` deliberately does **not**
  expose `IScriptProcessLogs`, so scripts cannot read logs until that API is designed (including whether a
  script may read another process's log).
- Virtualised rendering of very long logs on the GUI page (v1 relies on the 1,000-line cap).
- Filtering/search within a log, a host filter on the process list, and copy/export of a log.

## 12. Alternatives considered

- **Keep `Print` → terminal, add a separate log method instead** — rejected: the requested semantics are
  the Bitburner-inspired model (`Print` = script log, `TPrint` = terminal).
- **Two events** (`ProcessLogOutput` + `ProcessOutput`) instead of one typed event — rejected: a single
  typed record keeps append-then-publish ordering in one place and avoids a permanent dual API.
- **Persist logs in the save** — rejected: logs are execution state (never persisted, DECISIONS ## 48;
  AGENTS.md). A restarted script re-runs from the top, so a carried-over log would also be misleading.
- **Filename-based `tail`** — rejected for v1: ambiguous under multiple instances/args; PID matches
  `kill` and `ps` output.
- **Reading logs through `IScriptLauncher`** — rejected: widens the launch/management port, forces every
  launcher fake to carry log storage, and exposes log reads through the script-facing `ChildLauncher`.
- **Event text as the data source for the editor/GUI (no sequence numbers)** — rejected: a reader that
  snapshots after subscribing sees duplicates or gaps, and events raised outside the store lock arrive
  out of order; sequence cursors make reads idempotent.
- **State captured in a snapshot at terminal publication** — rejected: `Kill()` flips the process to
  `Killed` before it unwinds, so the snapshot would disagree with `ps` for that window.
- **Splitting multi-line values into several entries** — rejected: one `Print` call is one entry, so the
  cap, `tail -n` and the sequence numbers all count what the script actually did.
- **Throttling or capping `TPrint`** — rejected: terminal flooding is the player's responsibility, as it
  was for `Print` before this change.

## 13. Breaking change & migration

`Print` changes destination for existing player scripts: scripts that used it as their only feedback now
write to a log instead of the terminal. This is the intended feature, with mitigations in scope: `run`
and editor-Run already announce `Running … (PID n)`, and the terminal announcement gains a
`tail <pid>` hint so the new location is discoverable; process failures still reach the terminal and the
editor; the log is reachable in three places. No save-format change; no authored `Content/` scripts use
`Print` (verified). Tests that use `Print` as their observation channel migrate per §14.

## 14. Test plan

Test names follow `MethodName_StateUnderTest_ExpectedBehavior`; reusable setup stays in each project's
`Infrastructure/`.

- **NullByte.Scripting.Tests**
  - `ScriptServiceTests`: Print lands in `GetProcessLog` and raises only Log-kind events; TPrint raises
    Terminal-kind and is absent from the log; parent/child logs are separate; null prints an empty line;
    the line cap drops oldest and reports `DroppedLines`; finished logs are retained then pruned past
    the finished cap; session replacement clears the store; a save-restarted script has a new PID and an
    empty log.
  - `ScriptProcessLogTests` (host-internal): the log exists from launch and is empty; sequences are
    gap-free and monotonic under parallel prints; `GetProcessLog(pid, afterSequence)` returns only newer
    lines and exposes a gap through the first entry's `Sequence`; over-long lines are truncated; the mirrored state
    flips at `Kill()` and is final before the terminal event is raised; the failure message is captured;
    appends and events after the store was cleared are dropped (Log and Terminal); `LogsCleared` is
    raised once per clear; one entry per `Print` call even with embedded newlines; timestamps are set and
    non-decreasing; `ParentPid` matches the launching process; a throwing append never faults the script.
  - `SourceScriptHostTests`: `SourceScriptHost` gains channel-separating callbacks (the existing
    single-callback overload forwards both channels, so current tests keep working); Print-then-cancel
    throws for both methods.
  - `ScriptCompilerTests`: TPrint is RAM-counted; Print+TPrint costs base + 0.2.
- **NullByte.Core.Tests** — `ScriptTerminalCommandTests`: `tail` for a known pid (default window of 50,
  `-n`, clamping, zero/negative/non-numeric `-n`), empty log, leading discarded / not-shown markers,
  failed-process footer, timestamp prefix, multi-line entry alignment, `started by` header part,
  unknown/pruned pid, invalid pid; the `run` announcement carries the `tail`
  hint; command registry/`help` includes `tail`.
- **NullByte.Presentation.Tests** — `FakeScriptLauncher` gains typed `RaiseOutput`; a new
  `FakeScriptProcessLogs` holds retained-log storage and can raise `LogsCleared`. Editor tests:
  tracked-document Log lines appended with pid prefix, untracked and TPrint lines not appended, many
  events coalesce into one ordered append, `OutputLines` stays bounded, cursors reset on `LogsCleared`,
  failures unchanged. `ProcessLogsViewModel` tests: list/select/live-append, an event raised between the
  initial read and the first drain neither duplicates nor drops a line, kill enabled only for a `Running`
  summary, `LogsCleared` empties list and selection. Follow state (following, paused with a pending-entry count, jump to latest), failure
  banner and empty states. Menu command raises `ProcessLogsRequested`.
- **Architecture.Tests** — no new dependency edges (Core port already exists; Presentation→Core,
  Scripting→Core unchanged); must pass unmodified.

## 15. Documentation updates (with implementation)

- `DECISIONS.md`: new entry (#50) — per-process logs, `TPrint`, retention caps (lines and line length),
  no persistence, separate read-side port, sequence-cursor reader model.
- `ARCHITECTURE.md`: scripting section (typed output, log store, `tail`).
- `CODEBASE.md`: ScriptApi method list, terminal script commands, editor Output note.
- `IMPLEMENTATION_PLAN.md` / `ROADMAP.md`: M9 note for the output split.
- Game Design Document §4.6: define `Print` (process log) vs `Tprint` (terminal) semantics.
- `EDITOR_SPECIFICATION.md`: Output panel now also receives tracked processes' `Print` lines.
- `NullByte.ScriptApi` XML docs (§4) and the `RunAsync` doc correction.

(`wiki/` is generated output — never edited by hand.)

## 16. Implementation slices

1. **Core + Scripting + ScriptApi**: typed output DTO/event, `IScriptProcessLogs` port (+ null
   implementation), log store with sequences/state mirror/detach, `TPrint`, adapter refactor, App handler
   now filters by kind (compile-forced). Scripting tests.
2. **Terminal `tail`** + Core tests + registry/help.
3. **Editor Output subscription** (signal + cursor drain, bounded Output sheet) + Presentation tests.
4. **GUI Process Logs page + menu button** + Presentation tests.
5. **Documentation pass** (§15).

Slices 1+2 should land together — slice 1 alone is the user-visible break with no way to read a log.

## 17. Acceptance criteria

- [ ] `nb.Print` output no longer appears in the terminal transcript; `nb.TPrint` does, exactly as
      `Print` did before (kind `Script`, text/null handling, cancellation behaviour).
- [ ] `tail <pid>` prints a retained process's log with header/dropped-lines handling; unknown,
      empty, and invalid pids produce the specified messages.
- [ ] Editor-launched (and terminal-launched, for open documents) `Print` lines appear in the editor
      Output panel with pid prefixes; `TPrint` lines never do.
- [ ] The workspace menu has a Process Logs entry; the page lists retained processes across hosts,
      shows the selected log live, and can kill a running selection.
- [ ] Logs survive process completion (bounded), are cleared on session replacement, and are never
      written to a save; a restarted script starts with an empty log under a new PID.
- [ ] Unit tests per §14 cover every new behaviour and the full suite passes; existing tests that used
      `Print` as their observation channel are migrated (§13).
- [ ] `NullByte.ScriptApi` XML docs match §4, including the corrected `RunAsync` sentence; RAM analysis
      counts `Print` and `TPrint` independently, and existing Print-only scripts keep their cost.
- [ ] `Architecture.Tests` pass unmodified (no new dependency edges).
- [ ] No save-format change: `CaptureProcesses`/`IScriptProcessPersistence` are untouched and no authored
      `Content/` script changes behaviour.
- [ ] Documentation per §15 is updated in the same change set; `wiki/` is not edited by hand.
- [ ] Slices land in the §16 order, with slices 1 and 2 together.

Added in the v0.2 review:

- [ ] Bounds hold: at most 1,000 lines of at most 2,000 characters per log, oldest dropped and counted;
      at most 20 finished logs; running logs never pruned; the editor Output sheet is bounded.
- [ ] Readers never see duplicates or gaps: lines carry per-process sequences, `GetProcessLog` takes a
      cursor, and a log's state always agrees with `ps` (a killed process is `Killed` immediately).
- [ ] A failed process's `tail` output and Process Logs entry show its failure message.
- [ ] A tight `Print` loop neither grows memory beyond the bounds nor stalls the UI (event drains are
      coalesced), and output of a replaced session never appears in the new session.

Added in the v0.3 review:

- [ ] One `Print` call is one entry (including values with embedded newlines); every entry has a
      non-decreasing timestamp shown by `tail`, the editor prefix and the Process Logs page.
- [ ] `tail` and the page show which process launched a script-launched process.
- [ ] `TPrint` is not throttled or capped by the game; a failing log append never faults the script.
- [ ] The solution compiles with `TPrint` on `IScriptApi` and any hand-maintained editor API data lists it.

Added in the v0.4 layout pass:

- [ ] The Process Logs page follows §9.1: two panes, failure banner, timestamped log area, disabled Kill
      unless running, both empty states, and the follow / jump-to-latest behaviour.

> Review note: the end of this section was cut off in the committed v0.1 (it stopped mid-bullet at
> "- [ ] U"). The first six criteria above are a best-guess reconstruction from §§4, 13, 14, 15 and 16;
> the original wording could not be recovered, so check them against intent.

## 18. Revision notes

**v0.2 (architecture review):**

- Added per-process line sequences and a cursor read contract; events are signals, reads authoritative (§5).
- Moved log reads to a separate `IScriptProcessLogs` port with `LogsCleared`; `ChildLauncher` does not expose it (§5, §10, §11).
- Log is created at launch; state mirrored at the `TrySetState` choke point; finalised before terminal events (§6.2).
- Added a line-length cap; session replacement detaches logs under `sessionGate` and suppresses late output (§6.2).
- `tail` defaults to the last 50 lines, markers for earlier lines come first, failure message shown (§7).
- Editor output uses coalesced cursor drains and a bounded Output sheet (now in scope) (§8).
- GUI page reads summaries and loads lines on selection; subscribes before reading (§9).
- Restored the truncated acceptance criteria (best-guess reconstruction) and added four review criteria (§17).

**v0.3 (decisions and follow-ups):**

- One `Print` call is one entry; timestamps are part of the spec (§3, §5, §6.2).
- `TPrint` is explicitly not throttled by the game (§3, §12).
- Added `ParentPid` (§5, §7, §9), the `IScriptApi` implementer checklist (§4) and the non-faulting append rule (§6.3).

**v0.4 (GUI layout):**

- Chose the split-view mockup and specified it in §9.1 (panes, header, failure banner, follow behaviour, empty states); deferred filtering and copy/export (§11).
