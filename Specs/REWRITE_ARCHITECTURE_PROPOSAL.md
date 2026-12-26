# NullByte Simplified Rewrite — Architecture Proposal

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — original rewrite proposal, partially implemented and superseded by the living documentation. Stages 1–2 (project layout, Core contracts, fixed-step engine, owner thread, Rx streams, starter network/filesystem/hacking/clock slice, terminal adapter and minimal WPF shell), the thin Roslyn scripting validation slice (`ScriptApi`, script host, `Actor.Script` adapter, terminal `run`) and a strict JSON content loading/validation slice (authoritative `Content/` manifest, Core records/balance/network, Presentation loader) are implemented, along with the generalized skills and activities validation slice (multi-skill courses, charisma, company careers/promotions, crimes, generalized requirements, persistence), the network server model, operations and programs validation slice (server ports, root/backdoor state, grow/weaken/hack cycle, port-opening programs, generalized timed-operation waiting, terminal and script adapters, persistence), and the narrative completion and flat-unlock conversion validation slice (file-derived discoveries, queued dialogue scenes with choices/completion, unlock metadata and journal guide entries, a state-dependent rule condition, content-gated terminal dialogue command, run/permanent boundaries and queued-scene save/load); later stages remain planned.
**Branch:** `feature/simplified-rewrite`
**Scope:** Whole-solution rewrite with no save, content or public-API compatibility constraints.

## 1. Goals and non-goals

### Goals

- Replace the current solution with a smaller, simpler architecture that preserves the game's concept and feel.
- Make one fixed-time-step, single-threaded game loop the only place that mutates game state.
- Route every state-changing input (WPF, terminal, scripts, external integrations, automated systems) through one typed command channel.
- Read game information through either immutable continuously updated views of selected state portions or typed queries.
- Use Reactive Extensions (`System.Reactive`) streams for game events in Core and consumers.
- Let narrative and progression react to game events by subscribing to the event stream and submitting typed commands back to the loop.
- Use a small number of projects with clear, compiler-enforced boundaries where those boundaries carry real weight.

### Non-goals and explicit trade-offs

- The game does not need to be bullet-proof. Strong transactional rollback, deterministic shutdown edge cases, unbounded-backlog protection and exhaustive subscriber isolation are not design drivers.
- No save-format, content-format, ScriptApi or public-type compatibility is required. Old saves and content may need migration or replacement when the rewrite ships.
- Failed commands and ticks still are not rolled back; handlers and systems should validate before mutating and keep mutation sequences simple.
- Offline progression and persisted timed operations remain out of scope unless added later.

## 2. Decisions

| Decision | Choice |
|---|---|
| Rewrite scope | Whole solution, built as a focused branch rather than incrementally editing the current runtime. |
| Compatibility | None required; new save and content formats are allowed. |
| Game-loop threading | One dedicated background owner thread processing queued work and fixed steps. |
| Game-state ownership | Only code invoked by the loop may mutate state. |
| Input path | All external inputs become typed commands through the same channel/channel API. |
| Reads | Immutable views (latest snapshot plus observable stream) or typed queries through the same mailbox. |
| Reactive Extensions | Used in Core and consumers. Replace the hand-rolled stream/observable delivery plumbing. |
| Narrative/progression | Subscribes to the event stream off-thread and submits commands; consequences appear on a later tick. |
| Event model | One event vocabulary replaces the separate Domain facts and Core events split. |
| Progression model | Flat named unlocks, one C# rule list shared by progression and narrative, permanent/run state split and in-place prestige reset. |
| UI host | WPF remains the application host. |
| Project layout | Keep `Core`, `ScriptApi`, `Scripting` and `Presentation` separate. Merge Domain/Content into Core and adapters into Presentation. |

## 3. Project layout

The production solution has four projects.

| Project | Target | Responsibility | Dependencies |
|---|---|---|---|
| `NullByte.Core` | `net11.0` | Game state, gameplay rules, fixed-step loop, commands, queries, views, events, narrative/progression runtime, content records, save snapshot model. No WPF, no file/network I/O. | `System.Reactive` only (plus optional logging abstractions if needed). |
| `NullByte.ScriptApi` | `net11.0` | Narrow script-facing contracts and immutable DTOs that compiled player scripts reference. | None. |
| `NullByte.Scripting` | `net11.0` | Roslyn compilation, script host/execution lifecycle and adapter mapping `ScriptApi` calls to Core commands/queries. | `Core`, `ScriptApi`, Roslyn packages. |
| `NullByte.Presentation` | `net11.0-windows` | WPF executable, views, view models, and adapters for JSON content loading, save files, settings, external integration host and composition root. | `Core`, `Scripting`, WPF/UI packages, `System.Reactive`. |

### Removed/merged projects

- `NullByte.Domain` merges into `NullByte.Core` (state and rules remain in feature folders).
- `NullByte.Content` definitions merge into `NullByte.Core/Content`; JSON content files stay in `Content/` and are loaded by a Presentation adapter. Content records are used directly by Core without a Content→Domain mapping layer.
- `NullByte.Infrastructure` collapses into `NullByte.Presentation/Adapters`. If a headless adapter test story later needs it, an adapter library can be extracted then.
- `NullByte.Wpf.Resources` merges into `NullByte.Presentation` resources.
- `NullByte.ContentEditor` is dropped or deferred; it can be rebuilt later on the simplified content model.

### Dependency rules

- `Core` references no other NullByte project and has no WPF or Roslyn dependency.
- `ScriptApi` references nothing.
- `Scripting` references `Core` and `ScriptApi`.
- `Presentation` references `Core` and `Scripting`.
- Compiled player scripts reference `ScriptApi` only. `ScriptApi` stays a separate assembly because .NET reference boundaries are per-assembly; merging it into Core or Scripting would expose game/runtime types to player code.

Tests follow the projects that own the behavior: `NullByte.Core.Tests`, `NullByte.Scripting.Tests` and `NullByte.Presentation.Tests`. Project references make the dependency direction visible without a separate architecture-test framework; a small reflection check can live in `Core.Tests` if desired.

## 4. Core contracts

```csharp
public enum ActorKind { Ui, Terminal, Script, System, Integration }

public readonly record struct Actor(ActorKind Kind, string Id = "");

public interface ICommand<TResult> { }

public sealed record CommandResult<TResult>
{
    public bool IsSuccess { get; }
    public TResult? Value { get; }
    public string? RejectionCode { get; }
    public string? Message { get; }
    // Ok(value), Rejected(code, message), Failed(message)
}

public interface IQuery<TResult> { }

public interface IGame
{
    GameView Current { get; }
    IObservable<GameView> Views { get; }
    IObservable<GameEvent> Events { get; }
    GameClock Clock { get; }

    Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default);

    Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default);
}
```

`IGameSession` is the minimal app-level wrapper around the active game so load/replacement can swap runtimes without long-lived consumers holding a stale `IGame`. It exposes the active `IGame`, forwards the streams across replacement and signals `Changed` only for run-specific state resets.

### Cancellation and completion semantics

- Commands and queries enter a bounded FIFO queue from any caller thread.
- Cancellation is primarily "stop waiting / do not enqueue"; once accepted, a command runs to completion in its batch and returns a result.
- A command task completes after the batch that executed it has published its snapshot and emitted that batch's events. It does not wait for Rx observers to process events.
- Ordinary gameplay rejection is a `Rejected` result, not an exception.

## 5. Game loop

A dedicated background thread named `NullByte Game` owns the loop. The thread scheduler is a thin wrapper around synchronous tick processing so tests can drive the same logic with a fake clock and no real threads or sleeps.

```text
loop:
  wait until work is queued or the next fixed step is due
  drain up to N queued items (commands and queries) in FIFO order
  execute commands in the batch; collect emitted events
  execute queries in the batch read-only
  accumulate elapsed real time * speed on the monotonic clock
  for each due fixed step, up to the bounded catch-up limit:
      advance simulation for fixedDt
      advance timed operations for fixedDt
      publish immutable GameView + emit collected events
  if no step was due but the batch did work:
      publish immutable GameView + emit events
  complete the batch's callers
```

### Ownership rule

The loop is the only place state changes. The only mutation entry points are the synchronous functions it calls:

- command handlers,
- simulation advancement for one fixed step,
- timed-operation advancement for one fixed step.

Narrative/progression, views, queries, script adapters, terminal code and UI code never mutate `GameState`. Narrative effects are commands and are applied on a later loop iteration.

### Clock and fixed step

- Default fixed step: 50 ms.
- Monotonic time source (`Stopwatch`/`TimeProvider`), speed multiplier, pause and stop.
- Bounded catch-up per iteration and a maximum accumulated game time so a stalled thread does not replay an unbounded backlog.
- Changing speed commits elapsed time at the previous rate before applying the new rate.

### Timed operations

Long-running actions (hack, grow, weaken, etc.) are explicit data advanced by fixed steps, not `Task.Delay` tasks. Each operation records its initiating actor as owner, progress and remaining duration. Completion and cancellation are processed on the loop; cancellation wins or completion wins, never both. Stopping a script submits a command that cancels operations owned by that script. Timed operations are not persisted initially.

## 6. Views and queries

### Views: continuous selected state

`GameView` is one immutable record composed of immutable section records for frequently changing state, for example:

```csharp
public sealed record GameView(
    PlayerView Player,
    SkillsView Skills,
    OperationsView Operations,
    ActivityView? Activity,
    ProgressionView Progression,
    NarrativeView Narrative);
```

- `Current` returns the latest published `GameView` from any thread.
- `Views` is an Rx observable delivering snapshots off the game thread. Slow consumers may coalesce or lag; there is no custom broadcast-stream machinery.
- Consumers select the portions they need with Rx operators, for example `game.Views.Select(view => view.Player).DistinctUntilChanged()`.

### Queries: on-demand reads

Stable or larger data (network overview, server details, directory listings, file contents, botnet state/configuration, save snapshots) is read through typed queries. Queries share the same FIFO queue and bounded batch as commands, execute read-only on the loop thread, and return immutable DTOs. A query never exposes mutable domain objects.

### Persistence boundary

A save request is a typed query that returns an immutable save-snapshot DTO captured on the loop at a batch/publication boundary. JSON serialization and file I/O happen off the loop in a Presentation adapter. Loading deserializes and validates a new state, constructs a replacement runtime and swaps it into the session.

## 7. Commands, events, narrative and progression

### Commands

- Commands are typed records grouped by feature (`HackCommand`, `ConnectCommand`, `PurchaseBotnetNodeCommand`, ...).
- Dispatch uses explicit feature-owned registered typed handlers through a central registry validated at construction, with an ordered update pipeline for simulation (see `Specs/GAME_ENGINE_HANDLER_ARCHITECTURE.md`). Reflection discovery, per-handler DI registration and one-class-per-command files are not used.
- `Actor` travels with the command and is used for operation ownership/cancellation and simple permission/capability checks where gameplay requires them. Complex layered policy decorators are removed; handlers do not branch on actor kind except through those small shared checks.
- Handlers are synchronous on the loop, perform no I/O and return typed results.

### Events

There is one immutable past-tense event vocabulary (`HackCompleted`, `ServerConnected`, `FileCreated`, `RuleApplied`, `NarrativeEntryAdded`, `AugmentationInstalled`, `PrestigeCompleted`, ...). It replaces the current separate `IGameFact` and `GameEvent` hierarchies.

- Handlers, simulation and timed operations collect events for the current tick/batch.
- At publication, the loop assigns sequence numbers, publishes the new `GameView`, then emits the events to the Rx event stream. Emitted order matches the applied state transitions.
- Delivery runs off the game thread through an Rx scheduler. Faulted/stopped runtime termination is simple: complete or error the streams; there is no replay-for-first-subscriber, bounded retention or custom observer-isolation layer.

### Narrative and progression

A narrative/progression service subscribes to the event stream and submits commands back through `IGame.SendAsync` with `Actor.System`:

1. Loop applies a transition and emits events.
2. Rx delivers an event off-thread to the rule subscriber.
3. The subscriber matches event-only rule triggers and submits `ApplyRuleCommand(ruleId, triggeringEvent)` (plus other typed commands such as marking a narrative entry seen or advancing dialogue).
4. The loop applies those commands on a later iteration, validating state-dependent conditions, applying the rule effects, publishing the resulting view and emitting events.

This makes consequences asynchronous by one loop iteration, which is acceptable and keeps the ownership rule intact. Session replacement disposes the old subscription and attaches the service to the new runtime. The full rule and progression model is in section 8.

## 8. Progression and narrative model

Progression covers feature unlocks, narrative messages and discoveries, dialogue, skills, activities, factions and augmentations/prestige. It is built from flat named unlocks, one unified C# rule list, JSON content for text and definitions, and a permanent/run state split.

### State split

`GameState` is divided into permanent and run-scoped progression state:

| `PermanentState` (survives prestige) | `RunState` (replaced on prestige) |
|---|---|
| Installed augmentations and install count | Player money, skills and current server |
| Faction favor | Network, servers and filesystem (except carried home files) |
| Purchased program IDs | Botnet and current activity |
| Home-server files and directories | Employment and company reputation |
| Permanent rule completions and permanent unlocks | Faction invitations, membership and reputation |
| Permanent narrative entries, seen flags and discoveries | Run rule completions and run unlocks |
| Completed dialogue entries and recorded choices | Queued augmentations, pending dialogue scenes and run narrative entries |
|  | Random state and progression mode |

Prestige is an in-place command on the loop that installs the queued augmentations, increments the install count, converts faction reputation to favor using the balance formula, and replaces `RunState` wholesale with a fresh run constructed from the catalogs and initial network. Only the listed permanent data and carried home files are copied across. There is no runtime/session replacement for prestige.

### Unlocks

- Unlocks are flat string IDs declared as C# constants (for example `unlocks.network-scan`, `unlocks.factions`).
- `IsUnlocked(id)` is a plain set lookup over permanent and run unlocks. There are no capability catalogs, capability unlock conditions, systems or milestones.
- Initial unlocks are a fresh-run default. Freeplay pre-grants every unlock at run creation, so gameplay checks do not branch on mode.
- Unlock display metadata and journal/guide entries live in JSON content; the journal guide is generated from the current unlocked set instead of a hardcoded query.

### Unified rules

Progression and narrative share one C# rule list:

```csharp
public enum ProgressionScope { Run, Permanent }

public sealed record ProgressionRule(
    string Id,
    ProgressionScope Scope,
    Func<GameEvent, bool> Matches,      // event payload only; safe off-thread
    Func<GameState, bool>? CanApply,    // optional loop-thread state check
    ImmutableArray<RuleEffect> Effects);

public abstract record RuleEffect;
public sealed record GrantUnlockEffect(string UnlockId) : RuleEffect;
public sealed record LogEntryEffect(string EntryId) : RuleEffect;
public sealed record QueueDialogueSceneEffect(string EntryId) : RuleEffect;
public sealed record RecordDiscoveryEffect(string DiscoveryId) : RuleEffect;
public sealed record EvaluateFactionInvitationsEffect : RuleEffect;
```

- The off-thread subscriber inspects only the event payload to find matching rules and never reads mutable `GameState`.
- It submits one typed `ApplyRuleCommand(ruleId, triggeringEvent)` with `Actor.System` per match.
- The loop handler checks completion for the rule's scope, evaluates `CanApply` on the owner thread, renders text templates from the event and state, and applies all effects as one command. Completion is idempotent by rule ID and scope.
- Content IDs referenced by rules stay in JSON content; triggers, effects and state predicates stay in C#.

### Narrative log and dialogue

- Narrative messages and discoveries append immutable entries to one log, each with a scope (`Run` or `Permanent`) and a `Seen` flag. `MarkNarrativeSeenCommand` updates the flag. There is no delivery queue, synthesized delivery ID or acknowledgement set.
- Discoveries are recorded through the same rule effects into permanent state when file-derived events match.
- Dialogue stays as authored JSON trees of entries, nodes and replies, with no requirements, conditional additions or condition references. Rule effects queue scenes as available; commands record reply choices, advancement and completion. Completed entries and choices belong to permanent state; queued scenes belong to run state.

### Other progression systems

| System | Simplified model |
|---|---|
| Skills | Keep accumulated XP and pure level formulas plus augmentation modifiers in `SkillRules`; emit a level-gain event on the loop when the derived level changes. |
| Activities | Keep JSON-authored courses, training, facilities, companies/careers/ranks, crimes and faction work mapped directly to Core records. Current activity and employment live in run state; fixed steps advance time and award XP, money and reputation; promotion is a pure check of skills and reputation; crimes use run random state. |
| Factions | JSON definitions keep a small flat typed requirement record plus enemies and work kinds. Invitations are evaluated on the loop by `FactionRules` through the rule list effect. Reputation is run-scoped, favor is permanent, and joining remains a command with the enemy-membership check. |
| Augmentations and prestige | JSON catalog with typed effect multipliers, prerequisites, seller factions, price/reputation and repeatability. `PurchaseAugmentationCommand` queues; `InstallAugmentationsCommand` performs the prestige reset described above. Modifiers are pure derived values; offer views are built directly by queries. |

### Removed progression machinery

`GameCondition` trees/evaluator/serialization, `FactPayloadFilter`, capability/system/milestone catalogs, `CapabilityAvailability`, all `IFactsProcessor` implementations, `NarrativeFactsProcessor`, `NarrativeDeliveryQueue` and its snapshot/acknowledgement bookkeeping, `DialogueAddition`/`Requirement` fields, the hardcoded journal guide and the save/session-swapping `PrestigeAsync` flow.

## 9. Content and persistence

### Content

- Content definition records live in `NullByte.Core/Content` and are used directly by gameplay/narrative code.
- JSON files stay under `Content/` with a small manifest. A Presentation adapter loads and validates them into immutable catalogs passed into the Core runtime.
- JSON holds authored content: unlock metadata and journal/guide entries, narrative log entries/templates, discoveries, dialogue trees, and gameplay definitions (activities, factions, augmentations, balance, network and programs). Triggers, state checks and effects are C# rules referencing content IDs.
- The content format is simplified where useful; no compatibility with the current content is required.

### Saves

- One straightforward versioned JSON save model covering durable permanent and run state (player, network, filesystem, botnet, activities, progression, narrative log and dialogue history, random state, clock progress).
- No serializer/migration/restorer pipeline or deep reference-validation layer initially; a version check and basic shape validation are enough.
- Named slots and five-minute autosave remain Presentation adapter concerns, with the same simple confirmation behavior in settings.

## 10. Consumers and adapters

- **WPF presentation:** view models bind to `GameView` sections via Rx and submit commands/queries; they never access game state or handlers. Keep CommunityToolkit.Mvvm, MahApps, AvalonEdit, Nodify and Rx where they earn their place; fold resources into the app project.
- **Terminal:** parser/dispatcher maps input strings to typed commands and queries and formats results/events. Completion uses queries. No direct state access.
- **Scripting:** Roslyn compiles scripts against `ScriptApi`; the Scripting host adapts script calls to commands/queries as `Actor.Script(id)` and delivers output through callbacks. Script cancellation submits an operation-cancel command. The shared Roslyn language service/editor integration can be simplified or deferred initially.
- **External integrations:** the WebSocket host lives in Presentation adapters and maps protocol requests to commands/queries with `ActorKind.Integration` and an explicit restricted command set.
- **Automated systems:** submit commands as `Actor.System`; never invoked inline during a tick.

## 11. What is removed compared with the current codebase

- Custom `BroadcastStream`, `GamePublisher`, `GameDynamicViewStream`/`GameEventStream`, replay-for-first-subscriber, drop-oldest queues and hand-rolled observer lifecycle machinery.
- Separate Domain facts and Core events vocabularies, four `IFactsProcessor` implementations and duplicated JSON fact-filter logic.
- `GameCondition` trees, capability/system/milestone catalogs, `CapabilityAvailability`, the hardcoded journal guide, `NarrativeDeliveryQueue` bookkeeping, dialogue condition fields and the save/session-replacing prestige flow.
- Obsolete one-class-per-command files, reflection/DI handler registration wiring and most of the large `GameFactory` wiring. (Feature-owned typed handler registration is introduced separately by `Specs/GAME_ENGINE_HANDLER_ARCHITECTURE.md`.)
- Content→Domain catalog mapping layers, save migration/restoration validation pipeline and `PendingCommandTracker`/health-monitor ceremony.
- Domain, Content, Infrastructure and Wpf.Resources projects, plus the standalone ContentEditor project for now.

## 12. Rewrite sequence

1. **Core skeleton and headless vertical slice (implemented):** four-project layout, contracts, synchronous tick engine with manual test seam, owner thread wrapper, command/query/view/event plumbing with Rx streams, fake-clock engine tests and Core runtime tests.
2. **First playable slice (implemented):** network/servers/virtual filesystem, connect/scan/hack and timed operations, simulation/clock, terminal parser, minimal WPF shell bound to views and commands.
3. **Progression, narrative, content and persistence:** event-subscriber rule engine, unlocks, narrative log, dialogue, content records/loader, save snapshot query and new save/load/autosave adapter.
4. **Scripting and remaining systems:** Roslyn host and `ScriptApi` adapter, skills/activities/factions/augmentations and in-place prestige, botnet/cloud servers, editor/integration adapters as needed. Defer or drop the content editor.

Each stage should end with the affected tests passing and the application runnable; later stages port remaining gameplay onto the same loop, command, view and event contracts.

### Pre-content-port validation slices (implemented)

Before porting the full `v0.8.5` content set, validate the remaining content-shape assumptions with four thin vertical slices. Each slice loads only a tiny representative JSON sample through the Presentation content adapter, uses the normal loop/command/query/view/event contracts, and includes save/load, snapshot validation and prestige/reset checks with deterministic tests.

1. **JSON content loading and validation (implemented):** load a minimal manifest and a representative subset of each needed content shape from JSON into immutable Core catalogs, with file/ID/field validation diagnostics and no fallback to `GameContent.Starter`.
2. **Generalized skills and activities (implemented):** one non-hacking course, one company career/rank with promotion, and one crime with success/failure outcomes and multi-skill XP, plus one requirement reading a non-hacking skill or company reputation. Validate generalized skill state, activity state/views, modifiers, employment as run state, events and persistence.
3. **Network server model, operations and programs (implemented):** one server with a required port, one port-opening program, root/backdoor state and a grow/weaken/hack cycle. Validate generalized timed operations, server bounds, root/port gating, program ownership/effects, persistence and at least one operation through the terminal and `ScriptApi`.
4. **Narrative completion and flat-unlock conversion (implemented):** one file-derived discovery, one queued dialogue scene with choices/completion, content-driven unlock gating of a command/UI feature, and one state-dependent rule condition. Validate the missing rule effects, dialogue state, run/permanent boundaries and save/load across a queued scene.

The full content port from tag `v0.8.5` starts only after these four slices pass. Port the network, activities, factions, augmentations, balance, progression and narrative content into the validated schemas then; botnet/cloud systems and full scripting parity remain separate decisions if they are in scope.

## 13. Risks and trade-offs

- Rx delivery is off-thread and has weaker back-pressure/isolation guarantees than the current custom stream; slow subscribers can lag or apply narrative effects later. This is accepted for simplicity.
- Rule matching off-thread must use event payloads only; state-dependent checks run on the loop when the submitted command is applied. Accidentally reading mutable `GameState` off-thread would break the ownership rule.
- Narrative consequences are eventually applied on a later tick rather than atomically in the same tick as the triggering event.
- Prestige replaces `RunState` on the loop, so every run-scoped piece of state must live in `RunState` (or be explicitly carried) for reset to be complete.
- No rollback after partial mutation; handler discipline and validating before mutating remain important.
- New save/content formats mean existing saves and authored content need conversion or replacement.
- A whole-solution rewrite temporarily leaves features unimplemented; the staged sequence keeps a runnable slice early.
