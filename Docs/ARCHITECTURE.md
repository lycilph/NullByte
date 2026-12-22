# NullByte Architecture

**Status:** The rewrite is in progress. Sections marked **implemented** describe code in the tree; sections marked **planned** are agreed targets from `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md`. Implemented slices include the playable network/filesystem/hacking/clock slice, scripting validation, narrative/progression unlocks, study activities, persistence, factions/augmentations/prestige, and hardware upgrades with the Enhanced interface.

## Project layout

| Project | Target | Responsibility | Dependencies |
|---|---|---|---|
| `NullByte.Core` | `net11.0` | Game state, gameplay rules, fixed-step loop, commands, queries, views, events, progression/narrative runtime, content records and save snapshot model. No WPF, I/O or Roslyn. | `System.Reactive` |
| `NullByte.ScriptApi` | `net11.0` | Narrow script-facing contracts and immutable DTOs referenced by compiled player scripts. | None |
| `NullByte.Scripting` | `net11.0` | Roslyn compilation, script host lifecycle and adapter mapping `ScriptApi` calls to Core commands/queries. | `Core`, `ScriptApi`, Roslyn |
| `NullByte.Presentation` | `net11.0-windows` | WPF host, views/view models and adapters for JSON content, saves, settings, external integrations and composition. | `Core`, `Scripting`, WPF/UI packages, Rx |

`NullByte.Domain`, `NullByte.Content`, `NullByte.Infrastructure` and `NullByte.Wpf.Resources` are merged into Core/Presentation. `NullByte.ContentEditor` is dropped for now.

## Core contracts (implemented)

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

public abstract record GameEvent
{
    public long Sequence { get; init; }
}

public interface IGame
{
    GameView Current { get; }
    IObservable<GameView> Views { get; }
    IObservable<GameEvent> Events { get; }
    GameClock Clock { get; }

    Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default);

    Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query, CancellationToken cancellationToken = default);
}

public interface IGameSession : IGame
{
    IGame Active { get; }
    void Replace(IGame game);
}
```

### Commands and queries

- All state changes enter through typed command records grouped by feature. Dispatch is a feature-grouped switch/handler method in Core; there are no handler registries or one-class-per-command files.
- Commands and queries enter a bounded FIFO mailbox from any caller thread. Queries execute read-only on the loop and return immutable results.
- Cancellation only prevents enqueueing. Once accepted, an item runs to completion in its batch.
- A command/query task completes after its batch has published the new view and emitted its events; it does not wait for Rx observers.
- Ordinary gameplay rejection is `CommandResult.Rejected`, not an exception.

### Implemented gameplay slice

Stage 1's `EarnMoneyCommand`, `GetMoneyQuery` and `MoneyEarned` remain as scaffolding and tests alongside the stage 2 gameplay systems.

Stage 2 implements the first playable slice:

- `GameSetup` describes servers, connections, seeded files, home hostname, starting directory/experience, random seed, balance values, content and initial run unlocks. `GameSetup.Starter` provides `home` plus `n00dles`, `kiosk-04`, `campus-wifi` and `foodnstuff` with starter files on `home` (including `scripts/hello.cs`) and the hardware advert `advert/new-cyberdeck.msg` on `n00dles`; its initial unlock list is empty. `GameRuntime` accepts a custom setup; tests construct it with a fake clock and scheduler.
- Networking commands: `ScanCommand`, `ConnectCommand`, `HomeCommand`. Queries: `GetNetworkOverviewQuery`, `GetServerDetailsQuery`, `GetPlayerProfileQuery`. Events: `ServersDiscovered`, `ServerConnected`, `WorkingDirectoryChanged`. `ConnectCommand` requires the `unlocks.remote-connect` unlock (see the progression unlock slice below).
- Filesystem commands: `ChangeDirectoryCommand`, `ReadFileCommand`, `WriteFileCommand`, `MakeDirectoryCommand`, `DeletePathCommand`. Queries: `GetDirectoryListingQuery`, `GetFileContentQuery`. Events: `FileCreated`, `FileModified`, `FileDeleted`, `FileRead`. `ReadFileCommand` resolves the path, returns the immutable file content and emits `FileRead(Hostname, Path)`; the terminal `cat` command dispatches it as `Actor.Terminal`. Paths are normalized slash-separated paths resolved relative to the current directory; files live only in in-memory Core state per server.
- Hacking commands: `HackCommand`, `CancelOperationCommand`, `CancelOwnedOperationsCommand`. Queries/events: `HackCompleted`, `SkillLevelGained`, `OperationCanceled`. Hacking is a timed operation with deterministic seeded outcomes, security increases and failed/successful experience; crossing a level threshold emits `SkillLevelGained`.
- Simulation commands: `SetSimulationSpeedCommand`, `SetPausedCommand`. Speed is valid from 0.1 to 100; pause freezes accumulation and timed operations.
- `GameView` now contains `PlayerView` (money, current/home server, directory, hacking level/experience), `OperationsView` (active timed operation progress) and an optional `ActivityView` (active study kind, course/facility IDs, mode, elapsed, tuition paid, hacking XP gained). Larger or on-demand data stays behind typed queries.
- Study activity slice: `GameContent` carries `StudyFacilities` and `StudyCourses` content records (starter: `rothman-university`, `summit-university`, `computer-science`, `algorithms`) validated by `GameSetup`. `BalanceConfig` adds `UnfocusedRewardFactor`, `ClassCostMultiplier` and `ClassExperienceMultiplier`. Commands `StartStudyCommand`, `StopActivityCommand` and `SetActivityModeCommand` validate before mutating; `GetStudyCatalogQuery` returns immutable study facilities/courses/offers with focused effective rates. `ActivityView` tracks the single active activity in run state; fixed simulation steps advance timed operations and then study, charging exact per-step tuition, awarding facility/balance/mode-adjusted hacking XP, emitting `SkillLevelGained` on threshold crossings, and auto-stopping with `ActivityStopped(InsufficientFunds)` when a full step is unaffordable. `ActivityStarted`/`ActivityStopped` carry payloads suitable for later rules. Focused/background mode switches update the view immediately without emitting an event and apply to subsequent steps only.

The terminal adapter (`NullByte.Presentation/Terminal/`) parses terminal input and dispatches these commands/queries through `IGame` using `Actor.Terminal`, formatting immediate results and asynchronous notifications such as skill level-ups without reading mutable Core state. `CommandTerminal` is the facade over a parser, formatter, dispatcher, a data-driven `TerminalCommandCatalog`, feature-grouped command handlers and a script runner. Each command has one descriptor owning its name, help line, availability, handler and argument completion specs; dispatch and `help` render from that catalogue, and its reusable completion providers resolve path, server-adjacency, terminal-operation, save-slot, study-course, eligible study-facility and static-option candidates from immutable views/queries (or the save service's off-loop slot listing). The composition root passes the same catalogue plus the session, save service and interface selection to `MainWindowViewModel`/`TerminalViewModel`, which owns completion analysis, matching/rewriting, popup state, acceptance and stale-result rejection; the shared `TerminalSurface` control hosts that state in both shells and owns key interception, caret placement and popup presentation. `hack` blocks the terminal until its timed operation completes or is canceled through Core's shared `HackOperationWaiter`, which owns subscribe-before-send, pre-identifier buffering and operation-id matching; the terminal only maps outcomes to entries. Its `run <path>` command loads a script from the current server's virtual filesystem, starts it in the background through `ScriptHost`, and publishes script output, diagnostics and failures through the terminal's `Notifications` stream so the terminal stays responsive. Activity commands are `study [course] [facility]` (lists catalog when no course is given), `activity`, `focus` (returns a background activity to focused mode) and `stop`; switching to background is the focused panel action, and `ActivityStopped(InsufficientFunds)` maps to a system notification. While a focused activity is active, the shared `ActivityPresenter` drives a blocking focused-activity panel in `TerminalSurface` that replaces the terminal input row with activity details and `BACKGROUND`/`STOP` buttons (`SetActivityModeCommand(Background)`/`StopActivityCommand` as `Actor.Ui`), while `TerminalViewModel` blocks input, completion, history and submission and preserves the typed draft until the view reports background mode or no activity.

### Scripting validation slice (implemented)

- `NullByte.ScriptApi` defines the narrow `IScriptApi` exposed to scripts as `nb`: `Print`, `GetPlayerAsync` and `HackAsync(threads = 1)`, plus immutable profile/hack DTOs and `ScriptApiException` with a stable `Code`. It references no other project.
- `NullByte.Scripting.ScriptHost` compiles top-level C# source with Roslyn into an in-memory assembly whose generated async entry point receives `IScriptApi`. Compilation errors map to line/column `ScriptDiagnostic` values. The whole run, including compilation and the script's own awaits, starts on the thread pool so it never runs on or resumes onto the caller's synchronization context such as the WPF dispatcher; compiled code loads in a collectible `AssemblyLoadContext` off the game loop.
- `ScriptApiAdapter` maps each script call to `IGame` using `Actor.Script(scriptId)`. `HackAsync` uses Core's shared `HackOperationWaiter`, which subscribes before sending `HackCommand`, buffers pre-identifier events and matches the operation's `HackCompleted` or `OperationCanceled`; the adapter maps rejection outcomes to `ScriptApiException` with the Core rejection code and canceled operations to `operation-canceled`. Canceling the script's `CancellationToken` stops waiting and `ScriptHost` submits `CancelOwnedOperationsCommand` for the script actor so partial operations never complete. Uncaught exceptions and rejections return a failed run result and cancel owned operations.
- Scripts share the same Core commands, queries and deterministic rules as manual play; no script code mutates game state directly.

### Narrative slice (implemented)

- Core content records live in `NullByte.Core/Content`. `GameSetup.Content` carries a `GameContent` catalog; the starter catalog defines the narrative entry `entries.first-hack` with the template `"First successful breach on {TargetHostname}. Something is listening back."`. There is no JSON content loader or I/O yet.
- One C# progression rule, `rules.first-successful-hack` with `Permanent` scope, matches successful `HackCompleted` events using only the event payload. `ApplyRuleCommand` runs on the loop, checks scope-specific completion, validates referenced content before mutating, renders the template from the triggering event, appends an unseen log entry and emits `RuleApplied` then `NarrativeEntryAdded`. Completion is idempotent per rule ID and scope; unknown rules are rejected with `rule-not-found` and missing content with `narrative-entry-not-found`.
- `ProgressionRuleService` is a disposable Core component that subscribes to `IGame.Events` off-thread, matches event-only triggers and submits `ApplyRuleCommand` as `Actor.System`. It never reads views, queries or clock state. The Presentation composition root attaches it to `GameSession` and disposes it before the session.
- `GameView.Narrative` exposes the ordered narrative log as immutable entries with entry ID, definition ID, rendered text, `Run`/`Permanent` scope and `Seen` flag. `MarkNarrativeSeenCommand` marks an entry seen and rejects missing entries with `narrative-entry-not-found`.
- The terminal maps `NarrativeEntryAdded` to a `Narrative: <text>` system notification and provides `journal`, which lists entries in order (`[new]` prefix for unseen entries) and marks listed unseen entries seen as `Actor.Terminal`.

### Progression unlock slice (implemented)

- `UnlockIds` declares flat public C# constants; the slice defines `UnlockIds.RemoteConnect = "unlocks.remote-connect"` and `UnlockIds.HardwareCommand = "unlocks.hardware-command"`. `ProgressionState` holds permanent and run unlock sets, checks both in `IsUnlocked(id)` and exposes the sorted effective union for immutable views. `GameSetup.InitialUnlocks` validates and seeds fresh-run run unlocks; snapshot restore replaces both sets instead of re-applying setup defaults.
- `GrantUnlockEffect` joins the closed rule effect set. `ApplyRuleCommand` validates every effect before mutation (blank unlock IDs reject with `invalid-unlock-id`; missing narrative content rejects with `narrative-entry-not-found`), completes the rule, emits `RuleApplied`, then applies effects in declared order. A newly effective unlock emits `UnlockGranted(UnlockId, Scope)`; granting an ID already held in either scope adds it to the rule's scope set without a duplicate event.
- `rules.first-scan` is a permanent rule whose payload-only matcher accepts `ServersDiscovered` and whose effects grant `UnlockIds.RemoteConnect` then log the permanent `entries.first-scan` narrative entry with the template `"You have opened the door to a wider world, you can now <connect> to other servers."`. Applying it emits `RuleApplied`, `UnlockGranted` then `NarrativeEntryAdded`; granting an ID already held in either scope omits `UnlockGranted` but still completes the rule and logs its entry. `ProgressionRuleService` default rules include it and submit `ApplyRuleCommand` as `Actor.System` off-thread; application remains asynchronous on a later loop iteration.
- `rules.read-hardware-advert` is a permanent rule whose payload-only matcher accepts `FileRead` for `n00dles` path `advert/new-cyberdeck.msg` and whose effects grant `UnlockIds.HardwareCommand` then log the permanent `entries.hardware-advert` narrative entry. Reading the advert unlocks the terminal `hardware` command without duplicating state on repeated reads.
- `GameView.Progression` exposes `ProgressionView(Unlocked)` with the sorted effective unlock IDs. The terminal surfaces the unlock message through `NarrativeEntryAdded` (mapped to `Narrative: <text>`) and journal entries; `UnlockGranted` has no separate terminal notification. It reads the progression view to hide `connect` and its `help` line until unlocked, treating locked `connect` input as an unknown command without sending a command. Core `ConnectCommand` separately rejects with `unlock-required` after blank-hostname validation and before target checks/mutation/events. `HomeCommand` is unaffected. The terminal similarly hides `hardware` and treats locked input as unknown until `unlocks.hardware-command` is granted, while Core `PurchaseHardwareCommand` rejects with `unlock-required` before availability checks/mutation.
- Save snapshots include `SnapshotProgression.PermanentUnlocks` and `RunUnlocks`. Validation rejects missing collections, blank IDs and duplicates within a scope; the same ID may exist in both scopes. A save captured between scan discovery and asynchronous first-scan rule application restores locked and cannot re-trigger the rule; this edge case is accepted.

### Factions, augmentations and prestige slice (implemented)

- `GameContent` carries in-code faction and augmentation catalogs (starter factions `test-lab`, `ghostline`, `nightwatch`, `redline`, `blackice-circle`, `null-order`; starter augmentations with typed `AugmentationModifier` effects, prerequisites, sellers, costs and repeatability) with `GameContent.Validate` rejecting unknown/duplicate/dangling definitions and invalid values. Faction definitions use flat `FactionRequirements(HackingLevel, Money, InstalledAugmentations)`, enemies and `FactionWorkKind` lists; only hacking work is executable in this slice while the enum/content field remains ready for future skills.
- `FactionState` stores run-scoped invitations/membership/reputation and permanent favor; `AugmentationState` stores permanent installed levels/install count and run-scoped queued purchases. `FactionRules` evaluates invitations on the loop (effective augmented hacking level, money and distinct installed augmentation count, enemy membership) and is invoked through `EvaluateFactionInvitationsEffect` on the repeatable `rules.evaluate-faction-invitations` rule (event-only matching on successful `HackCompleted`, `MoneyEarned`, hacking `SkillLevelGained`, `AugmentationInstalled`, `PrestigeCompleted`). Fresh runs are created by the internal run-reset module, which invites eligible factions and returns those `FactionInvited` events explicitly; engine startup applies them as bootstrap state and prestige emits them. `JoinFactionCommand` validates invitation/known faction/enemy membership.
- `StartFactionWorkCommand` starts a hacking `ActivityKind.FactionWork` activity (focused/background) with `FactionFormulas` fixed-step reputation and XP rates; `ActivityView`/`SnapshotActivity` retain faction/work/elapsed/reputation/XP fields. `GetFactionsQuery` returns immutable standings and requirement text. Terminal `factions` lists standings, `factions info <id>` shows detail, `factions join <id>` joins, and `factions work <id> [hacking]` starts focused work.
- `GetAugmentationCatalogQuery` returns immutable offers with resolved seller, queue/repeatable price and reputation formulas, prerequisites, effects, counts and availability plus favor-conversion preview. `PurchaseAugmentationCommand` validates seller membership/sale, ownership, prerequisites (installed or queued), reputation and funds, then charges, queues and emits `AugmentationPurchased`. `AugmentationModifiers.Calculate` derives multiplicative installed-only multipliers applied to hacking level/chance/speed/money/XP, study XP and faction reputation; `BalanceConfig` holds the new faction, favor and augmentation balance values.
- `InstallAugmentationsCommand` rejects an empty queue, installs all queued items (repeatable levels can accumulate), increments install count, converts reputation to favor with cumulative `FavorReputationBase`/`FavorReputationGrowth` thresholds, and delegates the run reset to the internal run-reset module. That module owns the permanent/run boundary: it captures permanent state into an explicit carry record (installed augmentations/install count, faction favor, permanent hardware, permanent progression and home-server files), constructs the fresh run, applies the carry, preserves simulation speed/pause and computes fresh-run invitations. Fresh player/network/files (home host captured and re-applied), activity/operations/random state, run progression and run faction standing reset while permanent rules/unlocks/narrative entries and fresh-run initial unlocks survive. The module returns ordered events: `OperationCanceled` for active operations, `AugmentationInstalled`, `PrestigeCompleted` and `FactionInvited` for each eligible fresh-run faction (including requirement-free factions). Terminal `install` validates that something is queued, cancels and awaits running scripts, then sends the command. Core's run-reset module remains the sole owner of run-state reset policy.
- Save version `4` adds `SnapshotFactions` (one entry per content faction with invited/joined/reputation/favor), `SnapshotAugmentations` (installed levels, ordered queue, install count) and faction-work activity fields; shape validation covers missing/unknown/duplicate entries, invited-and-joined, non-finite/negative standing, invalid levels and non-repeatable ownership/queue limits.
- `ActivityPresenter` handles both activity kinds for both shells: study keeps the existing catalog display and `FOCUSED · STUDY` heading; faction work resolves the faction name and shows `FOCUSED · FACTION WORK` with reputation/XP details while issuing shared focus/background/stop commands as `Actor.Ui`. Terminal `activity` output reuses the same display formatting and name-resolution helpers. Terminal completion providers cover faction subcommands/IDs (invited for join, joined for work/buy, all for info) and augmentation IDs/factions.

### Hardware upgrades and Enhanced interface slice (implemented)

- `GameContent.Hardware` holds `HardwareDefinition` entries with stable ID, name, description, price, `HardwareOwnershipScope` (`Permanent`/`Run`), prerequisite IDs and one or more extensible `HardwareEffect` records. Effects are `UnlockPresentationEffect(FeatureId)` and `GrantProgressionUnlockEffect(UnlockId)`; `PresentationUnlockIds.EnhancedInterface = "presentation.enhanced-interface"` is an opaque Core constant with no WPF dependency. `GameContent.Validate` rejects blank/duplicate IDs, missing names/descriptions, negative prices, undefined scopes, empty/invalid effect lists, and blank/duplicate/self/dangling prerequisites. The starter catalog defines `kestrel-ix` ("Kestrel-IX"), a permanent $250,000 cyberdeck with no prerequisites whose only effect unlocks the Enhanced interface presentation feature.
- `HardwareState` keeps permanent and run-scoped owned hardware sets. `PurchaseHardwareCommand(HardwareId)` validates unknown/blank ID, already owned, missing prerequisites, affordability and effect data before mutating, then deducts the price once, records ownership in the definition's scope, emits `HardwarePurchased`, and applies progression effects in declared order. A `GrantProgressionUnlockEffect` grants in the hardware's scope and emits `UnlockGranted` only when the unlock was not already held in either scope; presentation unlocks are derived from current ownership for queries/views and do not mutate progression. `GetHardwareCatalogQuery` returns immutable offers with metadata, prerequisites, effects, price, scope, ownership and `HardwareAvailability` (`Available`, `AlreadyOwned`, `MissingPrerequisites`, `InsufficientFunds`). `GameView.Hardware` exposes effective owned hardware IDs and effective presentation unlock IDs.
- Prestige carries permanent hardware ownership and permanent unlocks, and clears run-scoped hardware ownership and run unlocks with the run reset; snapshot restore restores ownership and progression directly without replaying effects. Save snapshot version `5` adds `SnapshotHardware(PermanentOwned, RunOwned)`; validation rejects missing collections, blank/duplicate/unknown IDs and ownership in the wrong scope. Earlier snapshot versions are unsupported. Terminal `hardware` (available after reading the `n00dles` hardware advert) lists the catalog with status and `hardware buy <hardware>` resolves IDs or display names case-insensitively and purchases as `Actor.Terminal`; completion offers `buy` and hardware IDs.
- Interface selection is a presentation preference, not gameplay state. `SettingsService` stores it atomically in JSON under `<LocalAppData>/NullByte/settings.json` separately from save snapshots and safely defaults invalid/missing files to classic. `InterfaceSelectionService` observes the active session view stream to derive whether Enhanced is unlocked, falls back to classic and normalizes the stored preference when locked after startup/load/session replacement, persists free explicit switches, and never forces a switch on unlock. The terminal `interface`, `interface classic` and `interface enhanced` commands list/toggle interfaces as `Actor.Terminal` and become available once hardware ownership grants the Enhanced presentation unlock (Kestrel-IX); completion offers `classic` and `enhanced`.

## Game loop (implemented)

A dedicated background thread named `NullByte Game` owns all mutation. The synchronous engine advances by explicit elapsed time, and the runtime can be constructed in tests with a fake `TimeProvider` and Rx scheduler so steps run without sleeps.

```text
loop:
  wait until work is queued or the next fixed step is due
  capture elapsed real time since the last iteration
  accumulate elapsed real time * current speed and run due fixed steps
    (bounded by MaxStepsPerIteration and max accumulated time)
  drain up to MaxBatchSize queued items in FIFO order
  execute commands; collect emitted events
  execute queries read-only
  advance timed operations on each fixed step
  if any step ran or the batch did work:
      stamp event sequence numbers
      publish immutable GameView
      emit collected events to Rx streams
  complete the batch's callers
```

- Default fixed step: 50 ms; up to 8 catch-up steps per iteration; accumulated time is capped at `FixedStep * MaxStepsPerIteration`. Speed starts at 1, not paused; `SetSimulationSpeedCommand` and `SetPausedCommand` change the clock.
- Elapsed real time is applied at the previous speed before queued commands execute, so changing speed or pausing commits prior elapsed time at the old rate.
- `GameClock` is an immutable snapshot (`Elapsed`, `Speed`, `IsPaused`) updated at publication.
- Timed operations are explicit data advanced by fixed steps, not `Task.Delay` tasks. Completion and cancellation are handled on the loop; operations carry their initiating `Actor` as owner and complete/cancel in start order without both happening.
- Events are stamped with sequence numbers at publication; `Views` publishes before `Events` for the same transition.

## Views and queries (partially implemented)

- `GameView` is an immutable record composed of immutable section records: `PlayerView`, `OperationsView`, `ActivityView` (optional active activity), `ProgressionView` (effective unlocked IDs), `NarrativeView` and `HardwareView` (effective owned hardware and presentation unlock IDs). `PlayerView` also carries hacking level-progress thresholds and the discovered server count used by the Enhanced stats panel without polling queries.
- `Current` returns the latest published `GameView` from any thread.
- `Views` and `Events` deliver off the loop through an Rx scheduler. Slow consumers may lag or coalesce; there is no replay-for-first-subscriber or custom broadcast machinery.
- Stable/larger data (network overview, server details, player profile, directory listings, file contents, study/faction/augmentation catalogs, save snapshots, and later botnet state) is read through typed queries sharing the mailbox. Queries never expose mutable state.
- `GetSaveSnapshotQuery` returns an immutable, versioned `GameSnapshot` captured on the loop; serialization and file I/O stay in Presentation adapters off-loop. Loading validates and constructs a replacement runtime before swapping it into `GameSession`.

## Commands, events, narrative and progression

There is one immutable past-tense event vocabulary (for example `MoneyEarned`, `HackCompleted`, `ServerConnected`, `FileCreated`, `SkillLevelGained`, `RuleApplied`, `NarrativeEntryAdded`, `FactionInvited`, `FactionJoined`, `AugmentationPurchased`, `AugmentationInstalled` and `PrestigeCompleted`).

The narrative rule service (implemented for the narrative, progression unlock and faction invitation slices above) subscribes to `Events` off-thread, matches event-only triggers and submits typed commands back via `IGame.SendAsync` with `Actor.System`. Consequences apply on a later loop iteration. The remaining rule effects, dialogue, discoveries and progression systems are planned; see `GAMEPLAY.md` and `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` for the rule and state model.

## Persistence boundary (implemented validation slice)

- Core defines versioned immutable `GameSnapshot` records (version `5`) covering clock elapsed/speed/paused, random generator state, player money/XP/location/discovered servers, per-server money/security, virtual files/directories, the active study or faction-work activity snapshot when present, faction standing (invited/joined/reputation/favor), installed/queued augmentations and install count, permanent and run-scoped hardware ownership, narrative entries with seen flags, completed rules for permanent and run scopes, permanent and run unlocks and the next narrative entry ID. Versions `1`–`4` snapshots are unsupported. Active timed operations and in-flight scripts are not persisted.
- `GameSnapshot` owns only the versioned envelope and composition; each subsystem owns its snapshot records and shape validation beside its state capture and restore (`NetworkState`, `FileSystemState`, `PlayerState`, `ActivityState`, `ProgressionState`, `FactionState`, `AugmentationState`, `HardwareState` and `SnapshotClock`). Shape validation runs in Core before a replacement runtime starts: version, matching setup server set with no duplicates, known player servers and normalized existing current directory, valid money/XP, server money/security bounds, normalized unique non-colliding paths, valid optional activity snapshot (defined kind/mode, known course/facility or faction/work kind, non-negative elapsed/tuition/XP/reputation), unique progression entry IDs with valid next ID, non-empty rule IDs/text, non-empty unique unlock IDs per scope, complete faction standing with valid values, valid augmentation levels/queue with non-repeatable ownership limits, and valid hardware ownership collections with known IDs in their defined ownership scope. Static topology, definitions, balance and content come from the `GameSetup` used to construct the replacement runtime.
- `GameSession` wraps the active `IGame`, exposes `Active` and `Replace(IGame)`, switches `Views` and `Events` to the replacement with Rx and disposes the replaced runtime after switching. Commands, queries and clock reads forward to the active runtime. `App` creates the initial `GameSession`; `ProgressionRuleService`, `ScriptHost`, `CommandTerminal` and view models bind to the session so they survive replacement.
- Presentation `SaveGameService` owns slot validation (`[A-Za-z0-9_-]{1,32}`), paths under `<LocalAppData>/NullByte/saves/<slot>.json`, `System.Text.Json` serialization (camelCase, string enums), atomic temporary-file writes and file reads off the loop. `LoadAsync` checks the version, deserializes, and invokes an injected `GameSnapshot -> IGame` factory to construct a fully validated replacement runtime without swapping it. Failed loads leave the current session runtime untouched. `ListSlotsAsync` enumerates valid existing `<slot>.json` files off the loop for completion, ignoring temporary files and invalid names and treating a missing save directory as no slots.
- The terminal `save [slot]` / `load [slot]` commands use slot `default` when omitted. Loading constructs and validates the replacement first; failed loads leave the current runtime, in-flight scripts and their operations untouched. Once a replacement is ready, loading cancels and awaits in-flight scripts before swapping it into the session, so no script or operation crosses the load boundary. Save migration, autosave, startup auto-load and slot UI remain deferred.

## Presentation shell (implemented)

`NullByte.Presentation` hosts the WPF application. `App` is the composition root: it loads `SettingsService` before showing the window, creates `StartupViewModel`, `MainWindowViewModel` and `UIDispatcher`, creates a `GameSession` around the initial `GameRuntime`, `ProgressionRuleService`, `ScriptHost`, `SaveGameService`, `InterfaceSelectionService` and `CommandTerminal` when the startup reveal begins, and attaches the session, terminal, shared command catalogue, save service and interface selection to the shell view model. It disposes view models, interface selection, terminal, rule service and session on exit. `MainWindowViewModel` composes status-bar, operations, shared `ActivityPresenter`, terminal and debug view models and owns the active interface state plus the Enhanced shell view models. `ShellWindow` hosts either `ClassicShellView` (unchanged classic layout) or `EnhancedShellView` (v0.8.5 three-column workspace shell with left menu, centre Workspace/Settings content and right Stats panel) under the shared `StartupOverlay`, and hosts the shared shell-level `DebugPanel` drawer (`Ctrl+B`, theme-aware slide-in/scrim, add-money and set-hacking-level sections submitting `EarnMoneyCommand` and `SetHackingLevelCommand` as `Actor.Ui`, retained across interface switches, hidden during startup). Both shells host the same `TerminalSurface` control backed by the existing `TerminalViewModel`, so terminal output/history/input/completion state and focused-activity blocking survive interface switches without recreating the session or terminal. `ActivityPresenter` tracks `GameView.Activity` through Rx for both shells and blocks the terminal while a focused activity runs; `TerminalSurface` replaces its input row with a read-only panel showing activity details and only `BACKGROUND` and `STOP` actions, moving focus to the panel and back to the terminal as the view changes. Enhanced view models (`EnhancedShellViewModel`, `EnhancedWorkspaceViewModel`, `EnhancedJournalViewModel`, `EnhancedStatsViewModel`, `EnhancedSettingsViewModel`) subscribe through the session and submit typed commands as `Actor.Ui`/`Actor.Terminal`; both shells bind the same `ActivityPresenter`, and Stats quick-saves to the `default` slot through `SaveGameService`. Terminal commands include `factions` (`info`/`join`/`work`), `augmentations` (`buy`), `install`, `hardware` (`buy`) and `interface`, with completion providers for subcommands/IDs; `TerminalFormat` maps `FactionInvited` to a system notification. The terminal adapter and completion providers are WPF-free and covered by `NullByte.Presentation.Tests` using a fake clock alongside view-model tests, including activity-presenter blocking and faction work panels, interface selection/fallback, Enhanced workspace/journal/stats/settings, shared terminal preservation and active-activity save round trips.
