# Core Vocabulary: Chronicle, EventRules, Lifetime and Requirements

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Scope:** Replace the overloaded `Progression` concept in `NullByte.Core` with four concern terms and split/rename the `Gameplay/Progression` code and its Core/Presentation adapters accordingly.

## Context and problem

`Progression` currently names several unrelated concerns in one concept and one folder:

- the event-rule engine (`ProgressionRule`, `ProgressionRules`, `ProgressionRuleService`, `RuleEffect` and its effect records);
- the persistent record of completed rules, unlocks, narrative entries, discoveries and dialogue history (`ProgressionState`, `ProgressionSnapshot`, `PermanentProgression`);
- retention lifetime (`ProgressionScope`, `Run` / `Permanent`);
- gating requirements and their formatting (`ProgressionRequirements`, `RequirementRules`);
- the unlock read model (`ProgressionView`, exposed as `GameView.Progression`).

`Gameplay/Progression/` also mixes narrative/dialogue/discovery state, misfiles `HardwareEffect.cs` away from `Gameplay/Hardware`, and leaves `GameEngine.Progression.cs` owning rule effect validation, effect application and template rendering alongside unrelated narrative/dialogue handlers.

The agreed vocabulary (recorded in `Docs/ARCHITECTURE.md`) is **Chronicle**, **EventRules**, **Lifetime** and **Requirements**. `Progression` remains ordinary English for advancement, but is retired as a Core type, folder, namespace and content-discriminator name.

## Goals

- Organize the existing `Gameplay/Progression` code into `Gameplay/Chronicle`, `Gameplay/EventRules` and `Gameplay/Requirements`, with `Lifetime` as a shared Core enum.
- Rename every Core, Presentation, test helper and test reference that uses the retired `Progression*` identifiers.
- Move hardware effect records into `Gameplay/Hardware` and rename the gameplay unlock hardware effect consistently.
- Extract loop-side rule effect validation/application and template rendering from `GameEngine` into an `EventRules` module.
- Preserve all gameplay behavior, command/query/event semantics, rejection codes, event ordering, view content, balance and persistence state semantics.
- Keep the existing hard invariants from `AGENTS.md`.

## Non-goals

- Reorganizing other Core concerns identified in the architecture review: generic `*Gameplay` message/read-model files, `GameState`/`GameSnapshot` placement outside this split, `GameEngine` simulation/projection extraction, per-feature offer-policy deduplication, `GameContent` validation split, or folder-axis changes.
- Renaming unrelated `*Rules`/`*Formulas` helpers (`SkillRules`, `HardwareRules`, `ProgramRules`, `CompanyRules`, `FactionRules`, `ActivityFormulas`, ...), moving `FactionRules.InviteEligible` or narrowing the inputs taken by `RequirementRules`.
- Changing rule triggers, effect behavior, narrative text, unlock behavior, command names, terminal commands, balance or views.
- Maintaining compatibility with old saves or old content packs. Per `AGENTS.md`, no compatibility shims or migrations are added; old saves and content are rejected by their version checks.

## User-visible behavior

- Gameplay, terminal commands, help text, completion, notifications, journal output, unlock gating, prestige and save/load behavior are unchanged.
- Save snapshots bump from version `8` to `9` because the serialized `GameSnapshot.Progression` property becomes `GameSnapshot.Chronicle` (JSON key `progression` → `chronicle`). Version `8` and earlier saves are unsupported and rejected; newly saved version `9` snapshots round-trip all chronicle state exactly as version `8` did.
- Authored content bumps from format version `1` to `2` because the supported hardware effect kind `grantProgressionUnlock` becomes `grantGameplayUnlock`. Format version `1` packs and the old kind are rejected. The checked-in `Content/manifest.json` declares format version `2`; the checked-in `Content/hardware.json` currently uses only `unlockPresentation`, so no authored effect value changes in the starter pack.
- Existing user-facing copy that uses "progression" as ordinary English (for example the hardware effect summary label `Progression unlock:`) is unchanged.

## Architecture and ownership

All existing dependency and threading invariants remain in force: definitions/content stay immutable, mutable state is owned and mutated only on the owner loop through typed commands and queries, views and snapshots are immutable, event matching stays off-thread using event payloads only, and rules apply on the loop with validation before mutation. No new project, package or dependency direction is introduced.

### Chosen terms and code homes

| Term | Owns | Code home |
|---|---|---|
| **Chronicle** | Persistent record: completed rules, unlocks, narrative entries, discoveries, dialogue scenes/choices; snapshot and prestige carry; unlock IDs; the narrative/dialogue message contracts | `NullByte.Core.Gameplay.Chronicle` in `NullByte.Core/Gameplay/Chronicle/` |
| **EventRules** | Event-matched rules, rule list and service, closed `RuleEffect` set, loop-side rule execution, rule command/event messages | `NullByte.Core.Gameplay.EventRules` in `NullByte.Core/Gameplay/EventRules/` |
| **Lifetime** | Run vs Permanent retention for recorded state and events | `NullByte.Core.Gameplay` in `NullByte.Core/Gameplay/Lifetime.cs` |
| **Requirements** | Content gating record and pure requirement checks/formatting | `NullByte.Core.Content.Requirements` in `Content/Requirements.cs`; `NullByte.Core.Gameplay.Requirements.RequirementRules` in `Gameplay/Requirements/RequirementRules.cs` |

### Rename map

| Current | New | Notes |
|---|---|---|
| `Gameplay/Progression/ProgressionState.cs` `ProgressionState` | `Gameplay/Chronicle/ChronicleState.cs` `ChronicleState` | Members keep their names; validation messages say chronicle instead of progression |
| `NarrativeEntryState`, `DialogueSceneState`, `DialogueChoiceState` | unchanged names | Move to `Gameplay/Chronicle/` |
| `PermanentProgression.cs` / `PermanentProgression` | `PermanentChronicle.cs` / `PermanentChronicle` | `PermanentNarrativeEntry` keeps its name; move to `Gameplay/Chronicle/` |
| `ProgressionSnapshot.cs` / `SnapshotProgression` | `ChronicleSnapshot.cs` / `SnapshotChronicle` | `SnapshotNarrativeEntry`, `SnapshotDialogueScene`, `SnapshotDialogueChoice` keep their names; move to `Gameplay/Chronicle/` |
| `UnlockIds`, `PresentationUnlockIds` | unchanged names | Move to `Gameplay/Chronicle/` |
| `ProgressionGameplay.cs` | split: `Chronicle/ChronicleGameplay.cs` and `EventRules/EventRuleGameplay.cs` | See message split below |
| `ProgressionRule` | `EventRule` | `Gameplay/EventRules/EventRule.cs`; `ProgressionScope Scope` becomes `Lifetime Lifetime` |
| `ProgressionRules` | `EventRules` | `Gameplay/EventRules/EventRules.cs`; rule ID constants and matching predicates unchanged |
| `ProgressionRuleService` | `EventRuleService` | `Gameplay/EventRules/EventRuleService.cs`; public lifecycle/behavior unchanged |
| `RuleEffect` and effect records (`GrantUnlockEffect`, `LogEntryEffect`, `RecordDiscoveryEffect`, `QueueDialogueSceneEffect`, `EvaluateFactionInvitationsEffect`) | unchanged names | Move to `Gameplay/EventRules/` |
| New `RuleExecutor` | `RuleExecutor` | `Gameplay/EventRules/RuleExecutor.cs`; loop-side validation, effect application and template rendering extracted from `GameEngine.Progression.cs` |
| `ProgressionScope` | `Lifetime` | `Gameplay/Lifetime.cs`, namespace `NullByte.Core.Gameplay`; values stay `Run`, `Permanent`; event/state/rule/view parameters/members named `Scope` become `Lifetime` |
| `ProgressionRequirements` | `Requirements` | `Content/Requirements.cs`, namespace `NullByte.Core.Content`; JSON key `requirements` unchanged |
| `RequirementRules` | unchanged name | Move to `Gameplay/Requirements/RequirementRules.cs`; behavior and inputs unchanged in this spec |
| `Progression/HardwareEffect.cs` (`HardwareEffect`, `UnlockPresentationEffect`, `GrantProgressionUnlockEffect`) | `Hardware/HardwareEffect.cs` (`HardwareEffect`, `UnlockPresentationEffect`, `GrantGameplayUnlockEffect`) | Move beside `Gameplay/Hardware`; content kind `grantProgressionUnlock` becomes `grantGameplayUnlock` |
| `GameView.Progression` / `ProgressionView` | `GameView.Unlocks` / `UnlocksView` | `Views/GameView.cs`; `NarrativeEntryView` scope uses `Lifetime` |
| `GameState.Progression` | `GameState.Chronicle` | Constructor, restore and snapshot capture updated |
| `PermanentState.Progression` | `PermanentState.Chronicle` | Holds `PermanentChronicle`; `RunReset` updated consistently |
| `GameSnapshot.Progression` / `SnapshotProgression` | `GameSnapshot.Chronicle` / `SnapshotChronicle` | `GameSnapshot.cs`; `CurrentVersion` `8` → `9`; validation calls `ChronicleState.ValidateSnapshot` |
| `Runtime/GameEngine.Progression.cs` | `Runtime/GameEngine.EventRules.cs` + `Runtime/GameEngine.Chronicle.cs` | Handler split below |

### Message split

- `ChronicleGameplay.cs` contains `MarkNarrativeSeenCommand`, `ChooseDialogueReplyCommand`, `CompleteDialogueEntryCommand`, `GetJournalGuideQuery`, `JournalGuideView`, `JournalGuideEntryView`, `NarrativeEntryAdded`, `UnlockGranted`, `DiscoveryRecorded`, `DialogueSceneQueued`, `DialogueReplyChosen` and `DialogueEntryCompleted`.
- `EventRuleGameplay.cs` contains `ApplyRuleCommand` and `RuleApplied`.

All command/query/event record shapes remain unchanged apart from the `Lifetime` type/member rename.

### Rule executor and engine split

- `GameEngine.Chronicle.cs` keeps the `MarkNarrativeSeenCommand`, `ChooseDialogueReplyCommand`, `CompleteDialogueEntryCommand` and `GetJournalGuideQuery` handlers with their existing validation, rejection codes and event emission.
- `GameEngine.EventRules.cs` keeps the `ApplyRuleCommand` handler's existing gate checks: required triggering event (`invalid-triggering-event`), known rule (`rule-not-found`), completion check for non-repeatable rules, loop-thread `CanApply` check, repeatable invitation check, and completion marking plus `RuleApplied` emission.
- `RuleExecutor` owns the closed-set effect validation pass (returning the same rejection code/message for invalid unlock, narrative entry, discovery or dialogue references) and the effect application pass in declared order, including template rendering and emission of `UnlockGranted`, `NarrativeEntryAdded`, `DiscoveryRecorded`, `DialogueSceneQueued` and `FactionInvited`. It reports events through the engine's existing emit boundary so sequence stamping and event ordering are unchanged.
- All effect validation still completes before any state mutation, including completion marking. The existing event order (`RuleApplied` before effect events, effects in declared order) is unchanged.
- `EventRuleService` keeps its current behavior: subscribe to `IGame.Events` off-thread, match event payloads only, submit `ApplyRuleCommand` as `Actor.System`, and let the loop evaluate state-dependent `CanApply` and apply effects.

### Presentation and content adapters

- `NullByte.Presentation/App.xaml.cs` creates `EventRuleService` from `NullByte.Core.Gameplay.EventRules`; disposal order is unchanged.
- `ContentLoader` maps JSON `requirements` to `Requirements`, accepts hardware effect kind `grantGameplayUnlock` and creates `GrantGameplayUnlockEffect`, and rejects `grantProgressionUnlock` as an unknown kind. `ContentLoader.CurrentFormatVersion` becomes `2` and `Content/manifest.json` declares `formatVersion: 2`.
- Terminal commands, `TerminalFormat`, `EnhancedJournalViewModel`, `InterfaceSelectionService` and presentation test fakes update their usings/types and read `GameView.Unlocks`; `EnhancedJournalViewModel` uses `Lifetime` for the entry scope. Behavior and displayed text remain unchanged apart from types that were never displayed.

## Implementation phases

### V1 — Core vocabulary split

- Create `Gameplay/Chronicle`, `Gameplay/EventRules`, `Gameplay/Requirements` and `Gameplay/Lifetime.cs`; move/rename the types, snapshots, state, IDs and messages per the rename map and message split.
- Move `HardwareEffect.cs` to `Gameplay/Hardware` and rename `GrantProgressionUnlockEffect` to `GrantGameplayUnlockEffect`.
- Rename `ProgressionRequirements` to `Requirements`; move `RequirementRules` to `Gameplay/Requirements`.
- Split `GameEngine.Progression.cs` into `GameEngine.EventRules.cs` and `GameEngine.Chronicle.cs`; extract `RuleExecutor` while preserving validation-before-mutation and event order.
- Update `GameState`, `PermanentState`, `Views`, `Persistence`, `RunReset` and `GameSnapshot`; bump `GameSnapshot.CurrentVersion` to `9` and rename the snapshot property/record.

### V2 — Adapters, content and persistence surface

- Update `ContentLoader`, `Content/manifest.json`, and the content loader's supported hardware kind and format version.
- Update Presentation composition (`App`), terminal commands, `TerminalFormat`, `EnhancedJournalViewModel`, `InterfaceSelectionService` and related view models to the new namespaces/types.
- Update save serialization expectations (`chronicle` JSON key) and unsupported-version behavior.

### V3 — Tests and documentation

- Update all Core, Presentation and Scripting test references/usings/builders/fakes; rename test classes or files whose names use the retired term (for example `ProgressionUnlockTests`).
- Update tests that assert snapshot JSON property names, content format version and unsupported version cases; add or retain coverage for `grantGameplayUnlock` mapping and rejection of `grantProgressionUnlock`.
- Update the living docs' code-name and version references: `Docs/ARCHITECTURE.md`, `Docs/GAMEPLAY.md`, `Docs/WPF.md`. Keep ordinary-English uses of "progression" (advancement prose). Mark the architecture vocabulary section as implemented once the code migration lands.

## Acceptance criteria

- `NullByte.Core/Gameplay/Progression/` no longer exists; the code lives under `Gameplay/Chronicle`, `Gameplay/EventRules`, `Gameplay/Requirements`, plus `Gameplay/Lifetime.cs` and `Gameplay/Hardware/HardwareEffect.cs`.
- No production source type, file, folder, namespace, member or content discriminator uses `Progression`; retained ordinary-English display/doc copy is the only exception.
- `Lifetime` replaces `ProgressionScope` with the same `Run` and `Permanent` values across events, state, snapshots, views, tests and Presentation consumers.
- `EventRule`, `EventRules`, `EventRuleService`, `RuleEffect` and the effect records live under `Gameplay/EventRules`; `RuleExecutor` owns effect validation/application/template rendering with identical rejection codes, validation-before-mutation and event order.
- `GameView.Unlocks` is an `UnlocksView`; `NarrativeEntryView` uses `Lifetime`; `GameView` still carries the same unlock IDs and metadata as before.
- `GameSnapshot.Chronicle` is a `SnapshotChronicle`; `GameSnapshot.CurrentVersion` is `9`; version `8` saves are rejected as unsupported and version `9` round-trips the same state as before.
- `ContentLoader.CurrentFormatVersion` and `Content/manifest.json` are `2`; `grantGameplayUnlock` maps to `GrantGameplayUnlockEffect`; format version `1` and `grantProgressionUnlock` are rejected.
- All existing gameplay behavior tests pass with renamed types and unchanged assertions; rule/narrative/dialogue/prestige/module-boundary tests still verify the same outcomes and event ordering.
- Core references only `System.Reactive`; no new project, package or dependency direction is introduced.

## Verification and documentation

Run from the repository root:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Run the affected Core test project first (`dotnet test NullByte.Core.Tests`), then Presentation and Scripting tests, then the full solution. Verification must include the existing narrative, dialogue, progression-rule, unlock, hardware, faction/augmentation, prestige and persistence tests after their name updates, plus tests for content format version `2` / `grantGameplayUnlock` and snapshot version `9` rejection/round-trip.

Docs to update with code names and versions: `Docs/ARCHITECTURE.md` (replace `Progression*` references in implemented-slice text with chosen names; snapshot version `8` → `9`; content format `1` → `2`; vocabulary section status), `Docs/GAMEPLAY.md` (same), `Docs/WPF.md` (`ProgressionRuleService` → `EventRuleService`). Do not edit generated wiki output or historical/superseded specs.

## Open questions and risks

- If having static type `EventRules` inside namespace `NullByte.Core.Gameplay.EventRules` causes compiler or readability friction, keep the type name `EventRules` but place it in `NullByte.Core.Gameplay` beside `Lifetime` rather than renaming it; do not reintroduce `ProgressionRules`.
- `RequirementRules` still takes `GameState` in this spec; tightening its inputs and moving the state-mutating invitation helper out of `FactionRules` remain separate follow-on candidates from the review.
- Version bumps intentionally reject existing local saves (version `8`) and content format `1` packs; this matches the repository's no-migration policy and is not considered a compatibility regression.
