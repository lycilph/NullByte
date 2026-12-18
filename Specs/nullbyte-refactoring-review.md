# NullByte: Focused Refactoring Review

Repository: `lycilph/NullByte`. Read-only review; nothing was changed or committed.

## Scope

**Read in full:** `Game.cs`, `GameFactory.cs`, `GameSaveRestorer.cs`, `App.xaml.cs`, `ScriptApiAdapter.cs`, `NetworkMapPageViewModel.cs`, `BotnetPageViewModel.cs`, `TerminalSession.cs`, `RoutineDispatcher.cs`, `Hack.cs`, `Grow.cs`, `ActivityPageViewModelBase.cs`, `ActiveActivityViewModel.cs`, `GameState.cs`, plus `AGENTS.md`, `CODEBASE.md` and `REFACTORING_SPECIFICATION.md`.

**Sized from directory listings only:** Domain (Activities, Networking, Players, Progression), `Core/Terminal/Commands`, `Core/Persistence`.

**Not reviewed:** Infrastructure serializer, tests, `CloudServers`/`Augmentations`/`Stats`/`Journal` view model bodies, `RoutineRegistry`, `Weaken`/`Backdoor`/`Connect`/`Scan`.

**Overall:** The layering is sound (enforced dependency rules, clear owner-thread model, the vocabulary refactor is done). The problems are concentrated in a few classes that accumulated several jobs, and in one pattern repeated across the codebase. Domain is compact and healthy; leave it alone.

---

## Prioritized list

| # | Area | Problem in one line | Effort | Payoff |
|---|------|---------------------|--------|--------|
| 1 | Game-session binding | The same resubscribe/stale-game boilerplate is copied into ~17 consumers | M | Very high |
| 2 | Timed terminal commands | `Hack`/`Grow` (and likely `Weaken`/`Backdoor`) are copy-pasted | S | High |
| 3 | `GameFactory` | World building, balance mapping, catalog mapping and handler wiring in one 29 KB class | M | High |
| 4 | `NetworkMapPageViewModel` | 54 KB view model containing graph algorithms and duplicated Core rules | M | High |
| 5 | `TerminalSession` | Transcript, prompt tracking and narrative gating behind three locks | M | Medium-high |
| 6 | Script API / capabilities | Two parallel capability tables, string literals, 10-parameter adapter | M | Medium |
| 7 | `GameSaveRestorer` | 170-line `Restore`, dense validation, duplicated server construction | M | Medium |
| 8 | `Game.cs` | 17-parameter constructor with silent fallbacks; several side jobs | M | Medium |
| 9 | `ActiveActivityViewModel` | Stringly-typed DTO fields; hand-rolled dialog state machine | S-M | Medium |
| 10 | `App.xaml.cs` | Composition root, startup, shutdown and script wiring in one file | S | Low |

Order rationale: 1 and 2 remove the most duplication for the least risk. 3 to 5 are the largest classes with the clearest seams. 6 to 10 are worthwhile but either lower leverage or riskier.

---

## Detail: top 5

### 1. Game-session binding (cross-cutting)

**Problem.** A search for `Changed += OnSessionChanged` finds about 17 consumers in the main app. Presentation: `ShellViewModel`, `WorkspaceViewModel`, `StatsViewModel`, `JournalViewModel`, `DarkWebPageViewModel`, `CloudServersPageViewModel`, `BotnetPageViewModel`, `NetworkMapPageViewModel`, `DebugViewModel`, `SettingsViewModel`, `SystemChannelViewModel`, `ActiveActivityViewModel` and others. Core and Scripting: `RoutineDispatcher`, `TerminalSession`, `ScriptService`, `ExternalIntegrationApplication`. Each re-implements activate/deactivate/dispose, dispatcher marshalling and `ReferenceEquals(game, session.Current)` checks after every await. `ActivityPageViewModelBase` already solves this well (coalescing refresh loop, `CanApply` guard), but only for the four activity pages.

**Improve it.**
- Add stable streams to `IGameSession`: `Views` and `Events`, built as `Changed.StartWith(Current).Select(g => g.Views).Switch()`. Consumers subscribe once and never handle replacement for streaming data. Keep `Changed` only for consumers that must reset local state.
- Promote `ActivityPageViewModelBase` into a general `GamePageViewModelBase` (activation, coalesced refresh, `ApplyAsync`, `SubmitAsync` with the UI actor). Make the activity base derive from it.
- Add a `session.SubmitAsUiAsync(...)` helper to remove the repeated `new Actor(ActorKind.Ui, "")` and try/catch.
- Use `session.Queries` everywhere instead of `game is IGameQueries` casts.
- Migrate one page at a time, starting with Botnet (small), then CloudServers, DarkWeb, Augmentations. Core-side consumers last.

### 2. Timed terminal commands

**Problem.** `Hack` and `Grow` have identical structure: `SetActiveOperation`, `BeginAsyncOutput`, fire-and-forget `ReportCompletionAsync`, then the same cancel/failure/exception branches. Wording has already drifted ("Hack … canceled" vs "Grow operation canceled").

**Improve it.**
- Introduce `TimedOperationRoutine<TResult>` (or `context.RunTimedAsync`) that owns the operation progress, async-output scope, cancellation handling and exception handling.
- Each command supplies only: name, usage, the command to submit, a start message, and a success formatter.
- Unify the cancel/failure wording in one place. Roughly 40 lines saved per command.

### 3. `GameFactory`

**Problem.** One 29 KB class does four jobs: builds the world; hand-maps `BalanceConfig` (about 70 repeated `GetDouble(..., nameof(...))` lines); maps the activity catalog (a static `internal` method that `GameSaveRestorer` also calls, so the wrong class owns it); and wires about 60 handlers and queries by hand through three overlapping public constructors.

**Improve it.**
- Extract `BalanceConfigMapper` (or bind from a dictionary by reflection or a source generator, with validation), `ActivityCatalogMapper` (alongside the existing faction and augmentation mappers), and an `InitialWorldBuilder` that the save restorer can share for server construction.
- Bundle the catalogs into one `GameContent` record, loaded once.
- Group handler registration into per-feature `RegisterXxx(...)` methods. Plain methods are enough; avoid a speculative plugin framework (see `AGENTS.md`).
- Collapse the three constructors into one required-parameters path plus a test helper.

### 4. `NetworkMapPageViewModel`

**Problem.** 54 KB containing BFS, layered layout with barycentre sweeps, filtering and sorting, camera state and the subscription lifecycle. The layout step mutates hidden state (`stableRanks`). Connect eligibility mirrors a Core rule ("backdoored servers connect from anywhere"), so the rule lives in two places. It hard-codes the program id `"network-map"`, which the docs call transitional.

**Improve it.**
- Extract a pure `NetworkTopologyLayout` (adjacency, BFS, layering, barycentre ordering, tray) taking the previous ranks as input and returning the new ones. It becomes unit-testable with no WPF.
- Extract `NetworkMapFilter` for search, filter and sort.
- Have Core return connect eligibility and reason (extend the network overview view) and delete the UI copy.
- Replace the program-id check with a capability check.
- Take the lifecycle from the base class in item 1.

### 5. `TerminalSession`

**Problem.** 17 KB with three locks (`sync`, `promptSync`, `narrativeSync`), two revision counters and five narrative/dialogue deferral fields. It does three jobs: transcript, prompt-state tracking, and gating narrative/dialogue output until commands finish. It also captures `SynchronizationContext.Current` inside Core, which is a UI concern in a lower layer.

**Improve it.**
- Split into a `TerminalTranscript` (output list plus events), a `PromptTracker` (hostname, root, directory, with its revision logic) and a `NarrativePresenter` (deferral gating plus acknowledgement). `TerminalSession` becomes a thin coordinator.
- Move marshalling to the Presentation layer, or inject a `IUiNotifier`, rather than capturing the context in Core.
- Use the stable streams from item 1 instead of its own resubscribe logic.

---

## Remaining items (brief)

6. **Script API and capabilities.** `ScriptApiAdapter` keeps a query-to-capability switch with string-literal ids next to Core's command-to-capability policy. Use one shared map or constants (or a `[RequiresCapability]` attribute). Replace the 10-parameter primary constructor with a small context object, and stop passing `this` into sub-adapters. Remove flat root-API methods that duplicate the `Server`/`Network`/`Process` sub-APIs.
7. **`GameSaveRestorer`.** Split into a snapshot validator (by section), a catalog cross-reference check, and a state rebuilder. Reuse the factory's world builder for servers. Move the legacy "empty ports, read authored content" fallback into a save migration. Stop reloading catalogs on every restore if they can be shared via `GameContent`.
8. **`Game.cs`.** Replace the 17-parameter constructor with a required dependencies record and remove the silent defaults (`new BalanceConfig()`, `() => 0.5`) that can hide wiring mistakes. Extract file-change publishing, location-change detection and view composition. Leave the loop and its concurrency semantics untouched; they are heavily tested.
9. **`ActiveActivityViewModel`.** Carry enums (`Kind`, `Mode`, `Lifecycle`) in the view DTOs instead of comparing strings. Extract a `FocusedActivityDialogController` for the semaphore/generation state machine. Remove the dependency on the static `StatsViewModel.SkillNames` and share the skill-stat view model with Stats.
10. **`App.xaml.cs`.** Split into per-layer `AddCore`/`AddInfrastructure`/`AddPresentation` extension methods and a startup/shutdown coordinator plus a script-to-terminal bridge class. Stable today, so low urgency.

## Minor items to check

- `GameState` constructor has 9 optional parameters that silently default; same pattern as `Game.cs` but lower risk.
- `BotnetNodeViewModel` hard-codes fallback limits (200 / 64 / 16) that duplicate configuration.
- `RoutineDispatcher` updates the shared `RoutineRegistry` capability set from the view stream while completion reads it. Not reviewed; verify thread-safety.
- `RoutineDispatcher(IGame, …)` convenience constructor wraps the game in a new `GameSession`; likely test-only.

## Process notes

- One branch per item, per `AGENTS.md`; record lasting decisions in `DECISIONS.md`.
- Nothing should be committed without explicit approval.
