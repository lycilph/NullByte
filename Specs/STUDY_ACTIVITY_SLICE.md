# Study Activity Slice Specification

**Status:** Implemented.
**Branch:** `feature/simplified-rewrite`
**Scope:** Narrowest activity slice for the rewritten architecture: university study courses only, with Core content/state/rules, fixed-step advancement, commands/queries/views/events, persistence, and minimal terminal interaction. Later activity kinds and systems remain out of scope.

## 1. Context and problem

The rewritten game currently implements the network/filesystem/hacking shell, scripting validation slice, narrative log, progression unlocks and save/load. It has no activity system. The previous implementation (commit `0f7c4a24` and earlier) had a broad activity system covering study, training, work, crime and faction work, with a WPF activities workspace, a focused-activity dialog, scripting adapters and save restoration. Porting that whole area at once would add several unvalidated systems at the same time.

This slice validates the new architecture against the simplest activity: a player starts a university course, the fixed-step loop advances it, tuition is charged and hacking experience accumulates, the resulting progress and events are published, and the activity survives a save/load cycle. It deliberately limits the authored content and gameplay surface so the slice can be implemented and verified without introducing the later general skill, employment, reputation, crime, scripting or JSON-content-loader systems.

## 2. Goals and non-goals

### Goals

- Validate authored Core content records for study courses and university facilities, supplied through `GameSetup.Content` without JSON I/O.
- Validate run-scoped current-activity state owned by the game loop and advanced only by fixed steps.
- Validate loop-thread command/query handlers with pre-mutation validation and stable rejection codes.
- Validate immutable `GameView` projection of changing activity progress, including live focused/background mode changes, and a typed catalog query for stable offers.
- Validate mode-switching commands as a first-class loop mutation: switching between focused and background while running changes subsequent rewards without resetting progress, is visible through the view, and drives a focused-mode blocking presentation.
- Validate the Presentation layer's focused-mode gate: while a focused activity runs, terminal input is blocked and the only available choices are switching to background mode or stopping the activity, presented as a focused-activity panel in the shell.
- Validate past-tense events for start, stop and skill level gain, suitable for later progression/narrative rule matching.
- Validate that an active activity is captured in a versioned save snapshot and restored without replaying elapsed rewards.
- Provide a minimal terminal workflow to list, start, inspect and stop a study activity.

### Non-goals

- Training, work/employment, companies/careers/ranks, reputation, crime, faction work or their UI pages/dialogs.
- Non-hacking skills (`strength`, `defense`, `dexterity`, `agility`, `charisma`) and the old `management`/`leadership` study courses. Those wait for the general skill system; this slice includes only hacking-awarding university courses.
- Augmentation modifiers, prestige, reputation/favor, botnet/cloud production and other simulation systems.
- JSON activity content loading, a content manifest, or compatibility with old `activities.json`.
- WPF activity workspace pages (course picker/facilities pages), a separate MahApps-style modal dialog and background-activity stats indicator. The minimal focused-mode blocking panel in the shell is in scope (section 3).
- `ScriptApi`/`Scripting` adapters for activities (`nb.Activities`).
- Progression rules, narrative entries or dialogue triggered by `ActivityStarted` (for example the old first-study milestone). Events must carry enough payload for that later work.
- Persisting stopped/completed activity history; old saves are unsupported (snapshot version 2 is rejected by the existing version check).

## 3. User-visible behavior

### Study catalog

The starter content provides two university facilities and two hacking-focused courses, matching the old authored values:

| Facility ID | Name | Experience multiplier | Cost multiplier |
|---|---|---:|---:|
| `rothman-university` | Rothman University | 1 | 1 |
| `summit-university` | Summit University | 2 | 3 |

| Course ID | Name | Cost/second | Hacking XP/second | Allowed facilities |
|---|---|---:|---:|---|
| `computer-science` | Computer Science | 0 | 0.5 | `rothman-university` only |
| `algorithms` | Algorithms | 40 | 2 | all study facilities |

- IDs are lowercase slugs matched case-insensitively. Names are explicit display names.
- A course with no `AllowedFacilityIds` is offered at every study facility. A course with a restricted list is offered only at those facilities.
- Effective cost per second is `course.CostPerSecond * facility.CostMultiplier * Balance.ClassCostMultiplier`.
- Effective hacking XP per second is `course.HackingExperiencePerSecond * (course.CostPerSecond > 0 ? facility.ExperienceMultiplier : 1) * Balance.ClassExperienceMultiplier * modeFactor`.
  - This preserves the old rule that free courses do not receive a facility's experience multiplier.
  - `modeFactor` is `1` in `Focused` mode and `Balance.UnfocusedRewardFactor` (default `0.8`) in `Background` mode.
  - Tuition is not reduced in background mode.
- `BalanceConfig` gains `UnfocusedRewardFactor = 0.8`, `ClassCostMultiplier = 1.0` and `ClassExperienceMultiplier = 1.0`, wired into `GameSetup.Balance` overrides like existing balance values.

### Starting study

- A player can have at most one active activity. Attempting to start while another activity is active rejects with `activity-already-running` and does not mutate state or emit events.
- `StartStudyCommand` accepts a course and an optional facility and a mode (default `Focused`).
- An omitted facility resolves to the cheapest eligible facility for that course by effective one-second cost; ties use catalog order.
- Course/facility matching is case-insensitive against IDs in Core. Unknown courses, unknown facilities, incompatible facility kinds and facilities not allowed for the course all reject with `activity-definition-not-found`.
- An invalid mode rejects with `activity-invalid`.
- Before starting, the handler checks one second of tuition at the chosen facility: if `CostPerSecond(facility, 1 second) > Player.Money`, it rejects with `insufficient-funds` and does not start or emit events. Equal funds are allowed. No tuition is charged at the moment of starting; charges accrue with fixed steps.
- A successful start records the activity at elapsed zero, spent zero and experience gained zero, then emits `ActivityStarted`. Study runs indefinitely until stopped or unaffordable.

### Advancing study

- Study advances only on fixed simulation steps, after timed operations advance in that step. Pausing freezes it, and speed changes scale how many fixed steps run; no wall-clock timers or `Task.Delay` are involved.
- For each fixed step while a study activity is active:
  - Compute the full-step tuition using the elapsed fixed step.
  - If the player cannot afford the full step's tuition, stop the activity immediately without charging that step, granting experience for it, or adding its elapsed time. Emit `ActivityStopped` with reason `InsufficientFunds`.
  - Otherwise subtract the tuition from player money, add the fixed step's hacking experience, and add the step duration and amounts to the activity's elapsed, money-spent and experience-gained totals.
  - If the hacking level increased during the step, emit `SkillLevelGained("hacking", previousLevel, newLevel)` after applying the step. At most one such event is emitted per step using the level before/after that step.
- A free course always succeeds without cost. A paid course with enough funds runs indefinitely; no automatic completion condition is added for study.
- `StopActivityCommand` clears the active activity and emits `ActivityStopped` with reason `Stopped`. With no active activity it rejects with `no-active-activity` without mutation or events.
- `SetActivityModeCommand` validates the mode (`activity-mode-invalid`) and requires an active activity (`no-active-activity`), then updates the mode so subsequent steps use the new reward factor. Changing mode does not alter already-awarded money, experience, elapsed time or totals, and is idempotent when the requested mode is already active. The updated mode is immediately visible in `GameView.Activity`; no event is emitted for a mode change in this slice. Mode changes are accepted from any actor through the same command channel.

### Terminal workflow

- `study` with no arguments lists the available study courses and their eligible facility offers using focused-mode effective rates (course ID/name, facility ID/name, `$X/s` or `free`, and hacking XP/s per offer). With an empty catalog it reports that no study courses are available.
- `study <course> [facility]` starts a focused study activity. Course and facility may be matched case-insensitively by ID or display name from the catalog query; the terminal sends canonical IDs to Core. With no facility, Core chooses the cheapest eligible facility. Success prints a line identifying the started course and facility; rejections print the Core rejection message as a terminal error. More than two arguments prints a usage error.
- `stop` stops the active activity and prints a confirmation; with no active activity it prints the Core rejection message as an error.
- `focus` switches a background active activity back to `Focused` mode and prints a confirmation; with no active activity it prints the Core rejection message as an error. It submits `SetActivityModeCommand(Focused)` as `Actor.Terminal`. Switching to `Focused` immediately enters the blocked presentation described below. Switching to `Background` is available through the focused-mode panel, not as a typed terminal command (typing is blocked while focused, and typing `background` while already background would have no gameplay effect).
- `activity` shows the active activity or `No active activity.` when idle. When active, output includes display names, mode, elapsed time, tuition paid and hacking experience gained, read from `GameView.Activity` and the catalog query.
- `help` includes the four new commands (`study`, `focus`, `activity`, `stop`).
- `SkillLevelGained` continues to produce its existing terminal notification. `ActivityStopped` with `InsufficientFunds` produces an asynchronous system notification mentioning that study stopped because funds ran out. To avoid duplicate lines, `ActivityStarted`, explicit `stop` and `focus` command results are returned by the command itself rather than also becoming notifications.

### Focused-mode blocking presentation

While an activity is active in `Focused` mode, the Presentation layer blocks terminal input and gives the player exactly two actions: switch the activity to background mode or stop it.

- **When the blocked state applies:** immediately whenever the published `GameView.Activity` is non-null with `Mode == Focused`, including right after starting `study`, after the terminal `focus` command succeeds, and after loading a save whose restored activity is focused. It clears as soon as a published view has no active activity or reports `Mode == Background`.
- **Terminal input is blocked:** the terminal input box and Run button are hidden/replaced by the focused-activity panel (and programmatically disabled), and `TerminalViewModel` cannot submit, complete or browse history while blocked. Activating the block closes any open completion popup and invalidates pending completion work. Existing typed draft input is preserved but cannot be edited or sent; when the block clears, the terminal input returns and regains keyboard focus through the existing `IsInputEnabled` focus path. Terminal output remains visible and read-only, and asynchronous system notifications (such as level-up or insufficient-funds stop) still append while blocked.
- **Focused activity panel:** the shell's bottom input row is replaced by a read-only focused-activity panel showing `FOCUSED · STUDY`, the course and facility display names, elapsed time, tuition paid and hacking XP gained (from `GameView.Activity` plus the catalog query), an error/status line for rejected actions, and exactly two buttons: `BACKGROUND` and `STOP`. No terminal input, Run button, completion popup, history control or other activity action is available in this state.
- **Actions:** `BACKGROUND` submits `SetActivityModeCommand(Background)` as `Actor.Ui`; `STOP` submits `StopActivityCommand` as `Actor.Ui`. Both buttons are disabled while their command is in flight to prevent duplicate submissions. If a command is rejected, the panel remains visible and shows the rejection message; on success the published view changes (background mode or no activity), which hides the panel and restores the terminal through the normal view subscription rather than imperative dialog coordination.
- **Background mode:** while an activity is active in `Background` mode, the focused panel is hidden and the terminal is enabled and focused normally. The player can inspect it with `activity`, stop it with `stop`, or return it to focused mode with `focus` (which immediately re-enters the blocked presentation).
- **Presentation ownership:** blocking is a Presentation-layer interaction rule driven by `GameView.Activity`, not a Core command restriction. Core commands remain usable by other actors (for example future scripts running in background); Presentation simply does not offer any terminal or other activity action while focused other than the two panel buttons. The panel lives in the existing WPF shell rather than a new MahApps modal dependency.

## 4. Architecture and ownership

All mutation stays on the owner loop through the synchronous command handlers and fixed-step advancement described in `Docs/ARCHITECTURE.md` and `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md`. No new I/O, timers or background tasks are introduced; Presentation formats immutable views/queries and submits commands.

### Content records (`NullByte.Core/Content`)

Add immutable Core content records and starter data on `GameContent`, validated by `GameContent.Validate()` during `GameSetup.Validate()`:

- `StudyFacilityDefinition(string Id, string Name, double ExperienceMultiplier, decimal CostMultiplier)`
- `StudyCourseDefinition(string Id, string Name, decimal CostPerSecond, double HackingExperiencePerSecond, ImmutableArray<string> AllowedFacilityIds = default)`
- `GameContent.StudyFacilities` and `GameContent.StudyCourses` (default empty collections), plus the starter entries in section 3.

Validation rejects null entries, blank/untrimmed or case-insensitively duplicate IDs, blank names, negative/non-finite costs or experience, non-positive/non-finite facility multipliers, duplicate allowed-facility IDs and allowed-facility IDs that do not name a defined facility. Both courses and facilities are study definitions in this slice, so kind compatibility is implicit. An empty catalog is allowed for custom setups; commands then reject all study starts as `activity-definition-not-found`. `GameSetup.Starter` supplies the starter catalog.

### State and formulas (`NullByte.Core/Gameplay/Activities`)

- Public `ActivityKind { Study }`, `ActivityMode { Focused, Background }` and `ActivityStopReason { Stopped, InsufficientFunds }` enums (the kinds list expands with later slices).
- Internal mutable `ActivityState` holding the single active activity (`Kind`, canonical `CourseId`, canonical `FacilityId`, `Mode`, `Elapsed`, `MoneySpent`, `HackingExperienceGained`), owned by `GameState` alongside existing run state. When the later permanent/run state split lands, this belongs in run state.
- Internal pure `ActivityFormulas` helpers implementing the cost, facility factor, balance multiplier and mode factor rules above. Invalid `UnfocusedRewardFactor` outside `[0, 1]` or non-finite/negative inputs throw the same style of invalid-operation/argument exception as existing formulas, not a gameplay rejection.
- `GameEngine.AdvanceSimulation` advances timed operations and then the active activity.

### Commands, queries, events and view (`NullByte.Core/Gameplay/Activities` and `NullByte.Core/Views`)

Public contracts, wired through `GameEngine.ExecuteCommand`, `ExecuteQuery` and `CreateView`:

```csharp
public sealed record StartStudyCommand(
    string CourseId,
    string? FacilityId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<StudyStartResult>;

public sealed record StudyStartResult(string CourseId, string FacilityId, ActivityMode Mode);

public sealed record StopActivityCommand : ICommand<bool>;
public sealed record SetActivityModeCommand(ActivityMode Mode) : ICommand<bool>;

public sealed record GetStudyCatalogQuery : IQuery<StudyCatalogView>;

public sealed record StudyCatalogView(
    ImmutableArray<StudyFacilityView> Facilities,
    ImmutableArray<StudyCourseView> Courses);

public sealed record StudyFacilityView(
    string Id, string Name, double ExperienceMultiplier, decimal CostMultiplier);

public sealed record StudyCourseView(
    string Id,
    string Name,
    decimal CostPerSecond,
    ImmutableArray<string> AllowedFacilityIds,
    ImmutableArray<StudyOfferView> Offers);

public sealed record StudyOfferView(
    string FacilityId,
    decimal CostPerSecond,
    double HackingExperiencePerSecond);

public sealed record ActivityStarted(
    ActivityKind Kind, string CourseId, string FacilityId, ActivityMode Mode) : GameEvent;

public sealed record ActivityStopped(
    ActivityKind Kind, string CourseId, string FacilityId, ActivityStopReason Reason) : GameEvent;

public sealed record ActivityView(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    double HackingExperienceGained);
```

- `GetStudyCatalogQuery` runs read-only on the loop, preserves catalog/facility declaration order, returns each course's eligible offers with focused effective cost per second and focused effective hacking XP per second (balance multipliers applied, including the free-course facility rule). Stable catalog data is a query, not part of the hot view.
- `GameView` gains `ActivityView? Activity` (null when idle). Active activities are projected on every publication; stopped activities clear it rather than retaining last-activity history.
- Events are collected during commands and fixed steps and published with the existing sequencing/immutable-view ordering. `ActivityStarted` is emitted only when a start succeeds, never on rejection. `SkillLevelGained` reuses the existing event shape with skill name `"hacking"`. No `ActivityConfigurationChangedEvent` or last-activity event is added.

### Persistence (`NullByte.Core/Persistence`)

- Bump `GameSnapshot.CurrentVersion` from `2` to `3`; version 2 remains unsupported with no migration.
- Add nullable `SnapshotActivity Activity` to `GameSnapshot`:

```csharp
public sealed record SnapshotActivity(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    double HackingExperienceGained);
```

- Snapshot capture includes the active activity and its exact progress totals; an idle game captures `null`. Restore restores the exact activity, mode, elapsed time and totals (unlike the old restorer's forced-background workaround for its focused dialog) and continues advancing on later fixed steps without replaying prior rewards. Player money/XP already reflect all steps before capture.
- Snapshot validation rejects an activity with an undefined kind/mode, unknown course, unknown facility, a facility not allowed for the course, negative elapsed time, negative/non-finite money spent, or negative/non-finite experience gained. Validation uses the `GameSetup.Content` catalog used to construct the replacement runtime.

### Terminal adapter (`NullByte.Presentation/Terminal`)

- Add a feature-grouped `ActivityCommands` handler and register its descriptors (`study`, `focus`, `activity`, `stop`) in `TerminalCommandCatalog.Create`; map any new notification in `TerminalFormat.Notification`. The handlers use `Actor.Terminal`, the catalog query and `GameView.Activity`, and never read Core state directly.
- Usage/formatting behavior is in section 3. Tab completion is provided for the `study` course argument (all course IDs) and facility argument (eligible facility IDs for the resolved preceding course); other new commands take no arguments.

### Presentation focused panel (`NullByte.Presentation/ViewModels`, `Views`)

- Add a focused-activity view model (for example `FocusedActivityViewModel`) exposed by `MainWindowViewModel` and bound to the active game/session's `Views` through Rx and `IUiDispatcher`, like the existing focused view models. It projects `GameView.Activity` into panel visibility, display text and command state, resolves course/facility display names from `GetStudyCatalogQuery` (discarding stale results when the activity/session changes), and submits `Background`/`Stop` commands with `Actor.Ui`.
- Extend `TerminalViewModel` with a blocked flag (or equivalent) so `IsInputEnabled` is false while submitting or blocked; `SubmitCommand`, completion and history mutations are guarded while blocked. `MainWindowViewModel.AttachGame` wires the focused panel's blocking state to the terminal view model. Blocking is computed solely from published views/session replacement, so load, stop, auto-stop and mode changes all enter/leave the state consistently.
- `ShellWindow.xaml` binds the focused-activity panel over the terminal input row (`Grid.Row="3"`) when blocking, replacing the input box/Run button with the panel and its `BACKGROUND`/`STOP` buttons; the terminal output above stays visible. Code-behind key handlers must not process terminal keys while blocked, and the input focus behavior must move to the panel and back to the terminal when unblocked. Keep code-behind limited to focus/keyboard behavior as in `Docs/WPF.md`.

## 5. Implementation phases

1. **Core definitions and pure rules:** `GameContent` study records/starter catalog/validation, balance fields, `ActivityKind`/`ActivityMode`/`ActivityStopReason`, `ActivityState`, `ActivityFormulas`, and formula/content tests.
2. **Engine slice:** `ActivityState` in `GameState`, start/stop/mode command handlers, catalog query, activity fixed-step advancement with XP/level events, `ActivityView` in `GameView`, `ActivityStarted`/`ActivityStopped`, and gameplay tests including pause/speed and event ordering.
3. **Persistence:** snapshot version 3, `SnapshotActivity`, capture/validation/restore, and save/load tests including invalid snapshots and continuation after restore.
4. **Terminal, focused presentation and documentation:** `ActivityCommands` descriptors (`study`, `focus`, `activity`, `stop`) and formatting, notification mapping, `FocusedActivityViewModel` and terminal blocking wiring, `ShellWindow` focused panel and focus/keyboard handling, presentation tests covering mode switching and blocking, and updates to `Docs/ARCHITECTURE.md`, `Docs/GAMEPLAY.md` and `Docs/WPF.md` where behavior changes. No UI launch is required or allowed for this slice.

## 6. Acceptance criteria

- Starter `GameSetup` exposes the two facilities and two courses above through `GetStudyCatalogQuery` with effective focused rates: `computer-science` is free at `rothman-university` for `0.5` hacking XP/s; `algorithms` costs `$40/s` at Rothman for `2` XP/s and `$120/s` at Summit for `4` XP/s.
- `StartStudyCommand` rejects an active-activity conflict, invalid mode, unknown/disallowed course or facility and unaffordable course with the specified codes, without mutating state or emitting events; it accepts an omitted facility using cheapest eligible cost and starts valid study at zero elapsed/spent/XP with one `ActivityStarted` event.
- A fixed step for an affordable paid course deducts the exact step tuition, adds the exact mode/facility-adjusted hacking XP, updates the activity view totals and emits `SkillLevelGained` only when the level crosses a threshold. A free course charges zero and awards its rate. Background mode awards `UnfocusedRewardFactor` experience but charges full tuition.
- When funds cannot cover a full fixed step, the activity stops without charging or awarding that step, emits `ActivityStopped(InsufficientFunds)`, clears `GameView.Activity`, and later steps do nothing.
- `StopActivityCommand` clears an active activity and emits `ActivityStopped(Stopped)`; stopping when idle rejects without mutation/events. `SetActivityModeCommand` switches modes live: subsequent steps use the new reward factor and full tuition, prior elapsed/spent/XP totals are unchanged, repeated same-mode requests succeed idempotently, invalid mode rejects `activity-mode-invalid`, and idle requests reject `no-active-activity` without mutation/events.
- Mode changes are visible immediately in `GameView.Activity.Mode` and terminal `activity` output; the terminal `focus` command switches a background activity to focused and enters the blocked presentation.
- While an activity is focused, the terminal input is blocked (cannot submit, complete or navigate history, completion popup closed, draft preserved) and the shell presents the focused-activity panel with exactly the `BACKGROUND` and `STOP` actions. Background and Stop submit the typed Core commands as `Actor.Ui`, disable while in flight, show rejection messages on failure, and disappear through view updates on success. The panel is also shown for a restored focused activity and hidden when the activity becomes background, stops or auto-stops; after unblocking, terminal input is restored and focused.
- Pausing prevents activity advancement; speed and accumulated elapsed time advance only whole fixed steps; activity progress is visible in `GameView` and survives view publication snapshots.
- Save version 3 captures and restores an active study activity exactly, including its mode, and continues from saved progress with the restored mode's reward factor; idle saves have no activity; malformed/unknown activity snapshots and version 2 saves are rejected.
- Terminal tests cover `study` listing/start with ID or display-name matching and default facility, `focus`, `stop`, `activity`, usage/errors, help inclusion, insufficient-funds notification, study-driven level-up notification and live mode-switch rewards/errors.
- Presentation view-model tests cover focused blocking state transitions from `GameView.Activity`, terminal input/submit/completion guards and draft preservation, panel display values and `BACKGROUND`/`STOP` command dispatch as `Actor.Ui`, in-flight button disabling and rejection status, background-mode unblocking, auto-stop/session-replacement handling, and view-driven panel visibility.
- Existing core, scripting, presentation and persistence tests continue to pass after updating `GameView`/snapshot expectations.

## 7. Verification and documentation

- Run the affected project tests first (`dotnet test NullByte.Core.Tests`, `dotnet test NullByte.Presentation.Tests`, then the full solution when practical), plus `dotnet build NullByte.slnx` and `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- Add deterministic tests using fake/manual clock steps (no sleeps), including pure formula/content validation tests and boundary cases (exact funds equal to one-second cost, partial-step unaffordability, background factor, free-course multiplier rule, threshold crossing, multiple steps in one advancement).
- Presentation tests use `FakeGame`, inline/immediate dispatcher fakes and real runtime tests as existing views do; assert terminal input/completion blocking, draft preservation, panel command dispatch/rejection/in-flight state, view-driven hide/show and restored focused blocking without launching WPF or sleeping.
- Update `Docs/ARCHITECTURE.md` (implemented gameplay slice, views/queries, snapshot version and terminal adapter), `Docs/GAMEPLAY.md` (study behavior, mode switching and balancing rules) and `Docs/WPF.md` (terminal commands, focused-activity blocking panel, input/focus behavior and view-model wiring). Do not add history documents or rewrite the architecture proposal; this spec remains the review artifact until the slice is implemented.

## 8. Resolved decisions, open questions and risks

### Resolved decisions

- **Charisma courses deferred:** `management` and `leadership` wait for the general multi-skill model; this slice keeps only hacking-awarding study courses.
- **Mode restoration:** loading restores the saved activity mode exactly and continues with that mode's reward factor; a restored focused activity immediately blocks the terminal with the focused panel.
- **Focus/background modes are in scope:** the slice includes `ActivityMode`, starting in either mode, live `SetActivityModeCommand` switching, the terminal `focus` command, the focused-panel `BACKGROUND`/`STOP` actions, immediate view projection, reward-factor tests and mode persistence.
- **Focused-mode blocking:** while a focused activity is active, terminal input is blocked and the only available actions are changing to background mode or stopping the activity, presented by a focused-activity panel replacing the terminal input row in the WPF shell.

### Open questions

None. Remaining items are implementation risks.

### Risks

- **Risk — fixed-step cost granularity:** Tuition and XP accrue per fixed step, and an unaffordable step is skipped entirely rather than partially charged. This matches the old simulation's simple behavior but means changing fixed-step configuration changes exact totals; tests should assert deterministic step counts and tolerances for floating-point XP.
- **Risk — snapshot versioning:** Bumping `CurrentVersion` to 3 intentionally breaks existing version 2 saves with no migration, consistent with the rewrite's no-compatibility rule. Existing persistence tests and fixtures must be updated.
- **Risk — mode-change event consumers:** Mode changes update the view without emitting a dedicated event. Later UI/script consumers must observe `GameView.Activity.Mode`; if progression or scripting later needs mode-change transitions, add a past-tense event then rather than speculating now.
