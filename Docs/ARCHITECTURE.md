# NullByte Architecture

**Status:** Implemented. The rewrite is a playable incremental hacking game in C# / WPF on .NET 11 with the legacy `v0.8.5` world, systems, narrative, dialogue and progression content migrated through Stages 1 and 2.

## Project layout

| Project | Target | Responsibility | Dependencies |
|---|---|---|---|
| `NullByte.Core` | `net11.0` | Game state, gameplay rules, fixed-step loop, commands, queries, views, events, chronicle/narrative runtime, content records, save snapshot model. No WPF, I/O or Roslyn. | `System.Reactive` |
| `NullByte.ScriptApi` | `net11.0` | Full structured script-facing contracts, immutable DTOs, `ScriptApiException` and `[RamCost]` metadata referenced by compiled player scripts. | None |
| `NullByte.Scripting` | `net11.0` | Roslyn compilation pipeline (includes, analyzers, RAM analysis, content-addressed cache), script host lifecycle and adapter mapping `ScriptApi` calls to Core commands/queries/events. | `Core`, `ScriptApi`, Roslyn |
| `NullByte.Presentation` | `net11.0-windows` | WPF host, views/view models and adapters for JSON content, saves, settings, new-game runtime replacement and terminal composition. | `Core`, `Scripting`, WPF/UI packages, Rx |

`NullByte.Domain`, `NullByte.Content`, `NullByte.Infrastructure` and `NullByte.Wpf.Resources` are merged into Core/Presentation. `NullByte.ContentEditor` is dropped.

## Core concern vocabulary

| Term | Concern | Home / naming |
|---|---|---|
| **Chronicle** | Loop-owned record of completed rules, unlocks, narrative entries, discoveries, pending scenes and completed dialogue paths, including snapshot and prestige carry | `Gameplay/Chronicle` |
| **EventRules** | C# event rules applied on the game-owner loop with pre-validated effects | `Gameplay/EventRules` (`EventRule`, `EventRules`, `RuleExecutor`, `TemplateRenderer`, `LoopRuleProcessor`) |
| **Lifetime** | Whether a recorded fact survives one run or permanently | `Gameplay/Lifetime.cs` |
| **Requirements** | Pure gating criteria and formatting shared by factions, company ranks and augmentations | `Content/Requirements.cs`, `Gameplay/Requirements` |

Other terms:

- **Definition**: immutable authored content records and catalogs (`Content/*Definition.cs`, `GameSetup`, `BalanceConfig`). Never mutable state, events or handlers.
- **State**: mutable per-feature world data with domain operations and save mapping (`*State.cs`). Never events, `IGame`, published views or query results.
- **Formula**: deterministic derivation from explicit values and modifiers (`*Formulas.cs`).
- **Message**: typed command, query, command-result and event contracts in `Gameplay/<Feature>/*Messages.cs`.
- **View**: immutable published `GameView` section shapes in `Views/`; `Views/GameView.cs` is only the envelope.
- **QueryResult**: immutable query-result shapes beside feature messages/handlers.
- **Handler**: loop-thread execution of one message: validate, mutate, emit; or read state for a query.
- **Simulation**: fixed-step advancement rules and order (`100` Operations, `200` Activities, `300` Botnet).
- **Projection**: assembly of immutable `GameView` from state.
- **Snapshot**: immutable saved shape, shape validation and capture/restore beside its owning state.
- **Loop**: owner thread, mailbox, clock accumulation, batching, publication and hot-swap session (`GameRuntime`, `GameSession`).

Definitions are immutable. State mutates only on the loop through typed commands. Views and snapshots are immutable. Event-rule matching uses event payloads only and runs on the loop immediately after each command or simulation step; state-dependent checks run in loop handlers or read-only narrative condition evaluation.

## Contracts and loop

```csharp
public enum ActorKind { Ui, Terminal, Script, System, Integration }
public readonly record struct Actor(ActorKind Kind, string Id = "");

public interface ICommand<TResult> { }
public interface IQuery<TResult> { }

public sealed record CommandResult<TResult>
{
    public bool IsSuccess { get; }
    public TResult? Value { get; }
    public string? RejectionCode { get; }
    public string? Message { get; }
    // Success(value), Rejected(code, message), Failed(message)
}

public abstract record GameEvent { public long Sequence { get; init; } }

public interface IGame
{
    GameView Current { get; }
    IObservable<GameView> Views { get; }
    IObservable<GameEvent> Events { get; }
    GameClock Clock { get; }
    Task<CommandResult<TResult>> SendAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default);
    Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

public interface IGameSession : IGame
{
    IGame Active { get; }
    void Replace(IGame game);
}
```

- Every feature registers its command handlers, query handlers and update handlers in `GameHandlerRegistry`; `GameCommandDispatcher` resolves missing handlers with `CommandResult.Failed` for commands and `NotSupportedException` for queries.
- Commands and queries enter a bounded FIFO mailbox from any caller thread. Queries run read-only on the loop and return immutable results.
- Cancellation only prevents enqueueing. Once accepted, an item runs to completion in its batch.
- A command/query task completes after its batch publishes the new view and emits its events, not after Rx observers finish.
- Ordinary gameplay rejection is `CommandResult.Rejected`, never an exception.
- `GameEngine.ExecuteCommand` validates player-facing capability gates before the handler, delegates to the handler, and then runs loop rules for events emitted by that command before returning the result. `AdvanceSimulation` runs the update pipeline and then loop rules for events emitted by that step.
- Publication stamps event sequence numbers, publishes the immutable `GameView`, then emits the collected events. Events emitted by rule effects are appended to the same publication after the event that caused them.
- Timed operations are explicit data advanced by fixed steps, not `Task.Delay`; `OperationWaiter` matches completion/cancellation events by operation ID.
- `GameRuntime` runs a dedicated background thread named `NullByte Game`; default fixed step is 50 ms, up to 8 catch-up steps per iteration, accumulated time capped at `FixedStep * MaxStepsPerIteration`. Elapsed time is applied at the previous speed before queued commands execute.

## Content loading and validation

- Authored content lives under `Content/` with `manifest.json` (`formatVersion: 5` and manifest-relative paths) and section files `narrative.json`, `activities.json`, `factions.json`, `augmentations.json`, `hardware.json`, `balance.json`, `network.json` and `programs.json`. Earlier manifest versions are rejected.
- `NullByte.Presentation/Content/ContentLoader` is the sole content adapter. It uses strict `System.Text.Json` options (camelCase, camelCase string enums with numeric values rejected, unknown properties and duplicate keys rejected, required properties enforced), keeps manifest paths inside the content root, maps DTOs to immutable Core records/setup, and calls `GameSetup.Validate`, `GameContent.Validate` and `BalanceConfig.Validate`. Invalid/missing content throws `ContentLoadException`.
- `Content/` contains the converted `v0.8.5` pack: 50 servers/68 links/7 seeded files, legacy balance values plus `analyzeDurationSeconds` and `startingMoney`, 6 skills, 25 augmentations with 23 modifier kinds, 4 facilities/8 courses, 3 companies/6 careers/30 ranks, 6 crimes, 8 factions, 7 programs, 16 narrative entries (legacy events, harvested initialization, retained hardware entries), 3 discoveries, 10 dialogue entries (7 topics/3 scenes), 40 unlock definitions (39 legacy capabilities + retained hardware unlock), 14 journal guide entries and retained hardware content.
- `Scripts/convert-legacy-content.ps1` deterministically regenerates checked-in JSON from git tag `v0.8.5` plus the retained hardware/home bundle and harvested prose. Runtime never reads legacy format files.

## Runtime state, modes and bootstrap

- `GameState` owns immutable content/setup references and mutable feature states: `PlayerState`, `NetworkState`, `FileSystemState`, `OperationsState`, `ActivityState`, `CompanyState`, `FactionState`, `AugmentationState`, `HardwareState`, `ProgramState`, `BotnetState`, `ChronicleState`, `ScriptState`, `DeterministicRandom`, simulation speed/pause and `ProgressionMode` (`Tutorial` default, `Freeplay`).
- `GameSetup.Mode` supplies the mode for fresh runs; `GameSnapshot.Mode` restores it. Mode is immutable for a run, survives save/load and prestige, and is exposed on `GameView.Mode`.
- `RunReset` owns fresh-run bootstrap and prestige:
  - Tutorial fresh runs grant every unlock definition with `initiallyAvailable: true` (`player.inspect`) as run unlocks and append the harvested `system.initialization` narrative entry once. Freeplay fresh runs grant every authored unlock ID as run unlocks and suppress the initialization entry and tutorial rules.
  - Prestige carries permanent state (installed augmentations/install count, faction favor, permanent hardware, permanent programs, permanent chronicle rules/unlocks/permanent narrative entries/discoveries/completed dialogue entries/ordered paths, home files/directories), creates a fresh state in the same mode, applies the carry, runs bootstrap again, and computes fresh-run faction invitations. Run milestones/unlocks/entries/pending scenes/employment/company reputation/network/activities reset.
- `GameSetup` carries servers, connections, seeded files, home server, starting directory/experience, random seed, balance, content, `Mode` and validated `InitialUnlocks`; it validates all records before a run can be created.

## Event rules and progression

- Rules are C# entries in `EventRules.All`; content holds message templates and IDs, not triggers or predicates. Each `EventRule` has a stable ID, `Lifetime`, payload-only `Matches`, ordered effects, `Repeatable`, and `TutorialOnly`.
- Milestone rules use legacy IDs (`tutorial.*`, 15 rules, run lifetime, `TutorialOnly`) and grant the exact legacy capability unlocks in authored order. Narrative event rules use legacy event IDs (`system.*`, 13 rules, run lifetime, `TutorialOnly`) and log the matching legacy message from the triggering event payload. Retained hardware rules (`rules.read-hardware-advert`, `rules.hardware-purchased`) keep permanent unlocks/entries; `rules.evaluate-faction-invitations` is a repeatable run rule.
- `LoopRuleProcessor` processes every event emitted by a command/update and any events appended by rule effects. For each triggering event it applies matching rules in table order, then evaluates scene eligibility, and announces any unannounced pending scene once. One-shot rules are recorded completed before effects; validation failures skip effects without completion. `RuleExecutor` validates referenced content before mutation and applies effects in declared order (`GrantUnlockEffect`, `LogEntryEffect`, `RecordDiscoveryEffect`, `QueueDialogueSceneEffect`, `EvaluateFactionInvitationsEffect`).
- `TemplateRenderer` renders legacy placeholders for all event payloads (`{hostnames}`, `{hostname}`, `{targetHostname}`, `{moneyTransferred}`, `{ramGb}`, `{cost}`, `{filename}`, `{path}`, `{nodeIndex}`, `{kindName}`, `{definitionId}`, `{crimeId}`, `{reward}`, `{threads}`, `{ramCost}`) and preserves unknown tokens. Events: `StatusInspected`/`RecordStatusInspectedCommand` and `ScriptStarted`/`RecordScriptStartedCommand` supply the legacy status and script triggers.
- Scene eligibility evaluates dialogue scene requirements read-only against the current loop state, queues eligible scenes only in Tutorial when not completed/pending, emits `DialogueSceneQueued(entryId, pendingNotice)` once, and sets the pending scene's `Announced` flag.
- `CapabilityGate` maps player-facing commands to flat unlock IDs. `GameEngine.ExecuteCommand` rejects gated commands from Terminal/Ui/Script/Integration actors with `unlock-required` before the handler when the mode is Tutorial and the unlock is not effective. `Actor.System` and loop-internal operations bypass gates. In Freeplay, all authored unlocks are seeded and capability gates are removed; economy, skills, program-opened ports and hardware presentation requirements remain unchanged.
- `UnlockIds` declares all legacy flat capability IDs plus `unlocks.hardware-command`. `ChronicleState` stores permanent/run unlock sets and exposes the sorted effective union. Program `GrantUnlockEffect`s grant permanent unlocks; Fast milestone grants are run-scoped; hardware grants follow hardware ownership scope.

## Narrative, discoveries, dialogue and conditions

- `GameContent` narrative records: `NarrativeEntryDefinition(Id, TextTemplate)`, `DiscoveryDefinition(Id, TextTemplate, Hostname, Path, Classification)`, `UnlockDefinition(Id, Name, Description, InitiallyAvailable)`, `JournalGuideEntryDefinition(Id, Title, Content, RequiredUnlockIds)` and dialogue entries with `Kind` (`Topic`/`Scene`), `Act`, `Category`, `Title`, `RootNodeId`, optional `Requirements`, optional `PendingNotice`, nodes with replies (`NextNodeId` nullable for terminal replies) and conditional `Additions`.
- Narrative conditions are content data only (`NarrativeCondition`): `AllOf`, `AnyOf`, `Not`, `MilestoneCompleted`, `DialogueEntryCompleted`, `DialogueChoiceRecorded`, `DiscoveryRead`, `CapabilityAvailable`, `ProgramOwned`. `GameContent.Validate` rejects malformed conditions, unknown IDs, dangling dialogue/discovery/program/unlock references and unknown milestone IDs (`NarrativeMilestoneIds`). `NarrativeConditionEvaluator` evaluates them read-only on the loop against chronicle/program state and optional active tentative path context; they are never used by event-rule matching.
- `ReadFileCommand` emits `FileRead`; the same handler looks up a matching discovery by hostname/path. First read records the discovery permanently and emits `DiscoveryRecorded`; in Tutorial it also appends a permanent narrative entry from the discovery message template, while Freeplay records the discovery without a tutorial message. Failed reads, listing/content queries and internal reads do not record discoveries.
- Dialogue runtime (`DialogueRuntime`, `ChronicleHandlers`):
  - Topics are available when requirements hold (requirement-free topics are always available), can be completed repeatedly, and completing one records permanent completion and replaces its committed reply path.
  - Scenes queue when requirements become true in Tutorial, carry pending notice/announced state, remain pending until completed, and are replayable from their committed path once completed. Completed entries/paths and discoveries are permanent; pending scenes are run-scoped and cleared by prestige.
  - `GetDialogueEntriesQuery` returns available entries with pending/completed flags. `GetDialogueConversationQuery(entryId, selectedReplyIds)` resolves the tentative path and returns node text, evaluated additions, reply options or terminal completion without mutating. `CompleteDialogueEntryCommand(entryId, selectedReplyIds)` validates availability, kind-specific scene state and the complete path before atomically recording completion/path, removing pending state and emitting `DialogueEntryCompleted`.
  - The terminal `system` command replaces `dialogue`; it lists pending scenes, available topics and completed `[replay]` entries, opens entries, applies `system reply <reply>` (auto-completing a terminal reply/node), and abandons via `system close`. Its tentative path lives only in the terminal session and is discarded on entry switch, session replacement or load.
- `JournalGuideEntries` carry legacy capability IDs in `RequiredUnlockIds`; `GetJournalGuideQuery` returns entries whose required unlocks are all effective (or all in Freeplay). The terminal `journal` and `guide` commands require `host.controls`.

## Capability gating map and scripting

- Terminal and Core gating follows legacy mappings: `status` (`player.inspect`, emits `StatusInspected`); `help`/`journal`/`guide`/`save`/`load`/`exit`/`programs` (`host.controls`); `scan` (`network.scan`); `analyze` (`network.analyze`); `connect`/`home` (`network.connect`); `nuke` (`server.root-access` + `action.nuke`); `openport` (`server.root-access` + owned opener); `backdoor` (`server.backdoor`); `hack`/`grow`/`weaken` (`server.operations`); file navigation/read/manage (`files.navigation`/`files.read`/`files.manage`); `run` (`scripts.execute`); script process launch and kill commands are gated in Core by `scripts.execute` and `scripts.control` respectively, while script inspection queries are adapter/terminal-gated by `scripts.inspect`; `botnet`/subcommands (`botnet.inspect`/`botnet.purchase`/`botnet.upgrade`); `cloud`/subcommands (`cloud.inspect`/`cloud.purchase`/`cloud.manage`); `study`/`train` (`activities.learn`); `company` (`activities.work`); `crime` (`activities.crime`); `activity`/`focus`/`stop` (`activities.manage`); `factions` (`factions.inspect`), `factions join`/`work` (`factions.manage`); `augmentations` (`augmentations.inspect`), `augmentations buy` (`augmentations.purchase`); `install` (`prestige.install`); `system` (`system.dialog`). `hardware`/`interface` keep retained hardware unlock/presentation rules; `reset` is never capability-gated. Locked terminal commands are hidden from help/completion and rejected as unknown when typed.
- Script compilation runs off the game-owner loop over immutable source and include snapshots supplied by Core queries; the compiler performs no host source/include I/O. Player scripts are top-level C# statements wrapped in a generated async entry point exposing `nb` (`IScriptApi`) and `args` (`string[]`), with `#line` mappings back to player files and support for type declarations after top-level statements. Compilation references only an allowlisted set of framework assemblies plus `NullByte.ScriptApi`, never `NullByte.Core`, `NullByte.Scripting`, `NullByte.Presentation` or other game assemblies. Compiled assemblies load in a collectible `AssemblyLoadContext` that shares only `NullByte.ScriptApi` from the host and unloads after execution.
- `#include "path"` directives resolve recursively against root-relative virtual paths, include each file once, allow at most eight levels of nesting, reject cycles, invalid paths and malformed directives, and accept only usings and type declarations in included files. Diagnostics are structured (`Id`, `Message`, `Severity`, 1-based line/column, optional `File`, 1-based end line/column): `NB1001` missing include, `NB1002` cycle, `NB1003` nesting limit, `NB1004` invalid path, `NB1005` malformed directive, `NB1006` executable include content, `NB1007` forbidden API, `NB1008` blocking wait, `NB1009` unbounded loop without a cancellable `ScriptApi` await and `NB1010` invalid RAM metadata. Warnings are reported alongside successful starts and never block execution; errors prevent emission.
- Static RAM cost is the legacy `1.6 GB` base plus the cost of every distinct `[RamCost]` ScriptApi method or property referenced by the script or its includes (overloads and method groups count once). Compilation results are cached by SHA-256 over the root path/source, every resolved include's path/content and compiler settings; simultaneous compilations of identical inputs share one task and edits to the root or an include produce a new key so stale results are never served.
- `ScriptHost.RunAsync` compiles off-loop, then awaits `RecordScriptStartedCommand` as `Actor.System` with hostname, filename, `threads = 1` and `ramCost = 0` before executing any script code; the first-script milestone is therefore in effect for the script's own API calls. `ScriptApiAdapter` checks non-command capabilities at the adapter boundary (`Player.Money`/`Player.GetSkillsAsync` require `player.profile`; server reads require `network.inspect` and used RAM `scripts.inspect`; botnet reads require `botnet.inspect`) and surfaces `ScriptApiException("unlock-required", ...)`; command-based script calls rely on Core gates. Script-originated commands run as `Actor.Script(scriptId)` and inherit the same gates as terminal commands.
- Script-oriented Core prerequisites keep terminal/UI defaults unchanged: hack/grow/weaken/backdoor/nuke/open-port commands accept an optional hostname (null targets the current server; an explicit hostname resolves a discovered server case-insensitively and targets its state without moving the player); targeted server file queries list recursively/read without discovery or `FileRead`, and targeted write/delete/move/copy commands use root-relative virtual paths, create missing parents, emit `FileCreated`/`FileModified`/`FileDeleted`, pre-validate cross-server copies, and are gated by `files.manage`; `SleepCommand` is a timed `sleep` operation targeted at `game time` that advances with fixed steps, pause/speed, cancellation and owned-operation cleanup, emitting `SleepCompleted`; `StartCrimeCommand` defaults to repeating and with `Repeat = false` stops after one completion with `ActivityStopped(Completed)`, while activity state, views and snapshots carry validated crime attempt/success counters and repeat state; server overview/detail query results include stable `ServerId`.
- Core owns authoritative script process state in `Gameplay/Scripting/ScriptState` (on `GameState.Scripts`): active process records with monotonic session-local PIDs, host `ServerId`, normalized filename, arguments, threads, total reserved RAM, running/completed/failed/killed state, ancestor PIDs, storage identity and process-local storage, plus in-memory pending-restart launch records. `StartScriptProcessCommand` validates capability, host existence/discovery, root access, file existence, arguments, threads, finite non-negative RAM and available host RAM (`server.RamGb - used RAM`) in that order before allocating a PID, reserving RAM, creating the record and emitting `ScriptStarted(ProcessId, Hostname, Filename, Threads, RamCost)`; over-capacity and rejected starts reserve nothing. `RecordScriptStartedCommand` remains the ungated ephemeral-source path and emits the same event with its supplied process ID (zero for source runs). `CompleteScriptProcessCommand` releases the reservation and removes active state and storage; `KillScriptProcessCommand`/`KillAllScriptProcessesCommand` mark running processes `Killed` once, discard their storage, keep RAM reserved until completion and emit `ScriptKillRequested` with the affected PIDs. Process queries expose running processes per server, single active records and used RAM (including killed processes awaiting cleanup). `PersistedScriptValue` plus `ScriptStorageCodec` define the immutable tagged storage hierarchy, normalization from script objects, validation and conversion back to cloned object graphs; actor-scoped storage commands/query enforce that only `Actor.Script("process-<pid>")` for the active process may read or mutate its storage, rejecting invalid keys/values with `invalid-storage-key`/`invalid-storage-value`. Pending restarts are queued, read and claimed once without emitting events, and validated for host server, normalized filename, non-null arguments, threads and persisted values. Prestige/fresh-run replacement clears all script state and pending restarts.

## Freeplay, reset and new game

- Freeplay starts with every authored unlock ID effective, skips milestone/narrative event rules and scene queueing, suppresses initialization/tutorial messages, still records discoveries permanently without tutorial text, and preserves money/skill/program-port/hardware requirements.
- `reset tutorial|freeplay` warns without `--confirm` (describing lost progress and autosave overwrite) and starts a new game in that mode with `--confirm`; missing/unknown arguments print usage. `reset` is ungated and visible in help/completion; scripts cannot invoke it.
- Presentation's shared `INewGameService`/`NewGameService` and `SaveGameService.NewGameAndReplaceAsync` serialize new-game creation with save/load through the save service operation gate: create a fresh runtime in the requested mode, cancel/await scripts, swap via `IGameSession.Replace`; failure leaves the current game active. Settings' Enhanced-only "New game" card shows current mode and requires on-page Confirm/Cancel before invoking the same service. Manual save slots and autosave settings are untouched; views/journal/interface refresh from the session stream and fall back to Classic when hardware is not owned.

## Persistence

- `GameSnapshot.CurrentVersion = 14`; earlier versions are unsupported and rejected. Snapshot sections: `Mode`; `Clock`; `RandomState`; `Player` (money, all six skill XP values, home/current/discovered server IDs, current directory); `Servers` (ID, hostname, cloud flag, RAM, money, security, open ports, root, backdoor); files/directories keyed by server ID; optional `Activity` (closed target discriminated by kind, mode, elapsed, money/reputation/XP gains); `Companies` (reputation/employment/career/rank); `Factions` (invited/joined/reputation/favor); `Augmentations` (installed levels, queue, install count); `Hardware` (permanent/run ownership); `Programs`; `Botnet`; `Chronicle`.
- `SnapshotChronicle` fields: permanent/run completed rules, permanent/run unlocks, next entry ID, narrative entries with seen flags, discoveries, `QueuedDialogueScenes(EntryId, NodeId, Announced)`, `CompletedDialogueEntries` and ordered `DialoguePaths(EntryId, ReplyIds)`. Validation rejects missing collections/fields, invalid mode, invalid IDs/duplicates, unknown dialogue entries/nodes/replies, invalid/incomplete/duplicate paths, missing paths for completed entries, queued entries that are completed, queued topics, and invalid nodes/announced state. Restore rebuilds state directly and emits no events.
- Presentation `SaveGameService` validates slot names (`[A-Za-z0-9_-]{1,32}`), reserves `autosave`, writes atomically off-loop, serializes save/load/new-game operations, validates version/deserialization and swaps replacements through `GameSession.Replace`. `AutosaveService` manages optional startup restore, five-minute saves and orderly-shutdown save; a failed restore starts a fresh game, reports a notice and blocks automatic writes for that run. Settings (`<LocalAppData>/NullByte/settings.json`) store interface and autosave preferences separately from saves.
