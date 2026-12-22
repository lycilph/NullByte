# Hardware Upgrades and Enhanced Interface — First Pass

**Status:** Draft for review

**Scope:** First-pass implementation of the hardware-upgrade system and the cyberdeck-unlocked v0.8.5-style workspace interface ("Enhanced" interface). Refines `Specs/HARDWARE_UPGRADES.md` for this pass.

## Context and problem

NullByte currently has a single classic terminal-centric shell. The rewrite needs a general purchasable hardware system whose effects can include presentation unlocks, and its first hardware upgrade must unlock an alternative full-workspace interface modelled on the v0.8.5 UI while keeping the current classic interface as the default. The terminal implementation must remain shared between both interfaces rather than forked.

Most of the v0.8.5 pages were backed by systems that do not exist in the rewrite yet. This pass therefore recreates the v0.8.5 workspace shell and a minimal workspace surface backed by implemented systems, without implementing missing gameplay systems.

## Goals and non-goals

### Goals

- Establish an extensible Core hardware-upgrade model with permanent and run-scoped ownership, purchase validation, immutable views/queries, and extensible multi-effect definitions.
- Add the first hardware upgrade, the permanent **Kestrel-IX** cyberdeck, which unlocks the **Enhanced** interface.
- Persist permanent and run-scoped hardware ownership in save snapshots, with correct prestige reset behaviour.
- Refactor the terminal into a shared implementation used by both the classic and Enhanced shells.
- Add a v0.8.5-style Enhanced shell with a minimal workspace (Terminal + Journal), Stats panel, and Settings interface selector over existing Core systems.
- Make interface selection a persistent presentation preference that is free to change, does not affect gameplay, and falls back safely to classic.

### Non-goals

- Recreating the v0.8.5 Study, Factions, Augmentations, Editor, Dark Web, Network Map, Botnet, Cloud Servers, Work, Training, Crime, System dialogue, or any other page/system in this pass.
- Recreating the v0.8.5 startup screen; both interfaces keep the current shared startup overlay.
- A hardware catalogue UI page in either interface; hardware is managed through the terminal in this pass.
- A full hardware catalogue or balance pass beyond the generic model and Kestrel-IX.
- An additional gameplay unlock effect for Kestrel-IX in this pass.
- Save or content migration for versions before this change.
- Making interface selection gameplay state or letting it affect simulation, progression, or balance.

## User-visible behavior

### Hardware catalogue and purchasing

- The terminal `hardware` command is hidden (treated as an unknown command and omitted from help/completion) until the player reads the seeded advert `advert/new-cyberdeck.msg` on `n00dles`. Reading the file emits `FileRead`; the permanent rule `rules.read-hardware-advert` grants `unlocks.hardware-command` and logs a narrative entry. Core hardware purchases reject with `unlock-required` until that unlock is granted.
- Once unlocked, `hardware` lists every defined hardware upgrade with its name, stable ID, description (or concise summary), price, ownership scope, prerequisites, effects, and current status (owned, available, missing prerequisites, or unaffordable). Already-owned upgrades remain identifiable as owned.
- `hardware buy <hardware>` accepts a hardware ID or display name case-insensitively and purchases it through Core as `Actor.Terminal`. Invalid usage, unknown hardware, already-owned hardware, unmet prerequisites, and insufficient funds return clear errors without changing money, ownership, or effects.
- On success, the purchase deducts the price once and reports the purchased hardware. Purchases work identically from either interface because both share the terminal.
- Terminal completion provides the `buy` subcommand and hardware IDs for the `hardware` command.

### First hardware: Kestrel-IX

| Field | Value |
|---|---|
| Stable ID | `kestrel-ix` |
| Name | `Kestrel-IX` |
| Ownership scope | Permanent (survives prestige and continues across runs) |
| Price | `$250,000` |
| Prerequisites | None |
| Effects | Unlock the Enhanced interface presentation feature (`presentation.enhanced-interface`) |
| Additional gameplay unlock | None in this pass |

The description identifies it as a premium operator cyberdeck, independent of interface naming; exact flavour copy may be adjusted during implementation without changing behavior.

### Interface selection

- The classic interface remains the default and keeps its current layout and behavior.
- The Enhanced interface is unavailable until the active game owns a hardware upgrade whose presentation unlock includes `presentation.enhanced-interface`. Kestrel-IX provides it.
- Once unlocked, switching between the interfaces is free and allowed at any time.
- Interface switching entry points:
  - The terminal command `interface` is hidden (treated as an unknown command and omitted from help/completion) until the active game owns hardware granting the Enhanced presentation unlock (Kestrel-IX). Once unlocked it lists the available interfaces and the current selection. `interface classic` selects classic; `interface enhanced` selects Enhanced, rejecting with a clear message while locked. Completion offers `classic` and `enhanced`.
  - The Enhanced interface Settings page shows an interface selector for classic and Enhanced. Enhanced is disabled with a lock/requirement hint naming the Kestrel-IX while unavailable. Selecting an available interface applies it immediately.
- Switching interfaces swaps only the presentation shell inside the existing window. It does not replace the game runtime or session and preserves game state, active operations/activities, scripts, terminal output/history/input, and completion state.
- The selected interface is a presentation preference stored separately from gameplay save snapshots, under `<LocalAppData>/NullByte/settings.json`, and persists across save/load and application restarts.
- If a stored preference is `enhanced` but the active game does not hold the presentation unlock at startup or after a session replacement/load, the effective interface falls back to classic and the stored preference is normalized to classic. Missing, unreadable, or invalid settings also default safely to classic. No error dialog is required.
- Buying Kestrel-IX does not force an interface switch; the player selects the Enhanced interface explicitly afterwards.

### Enhanced interface

The Enhanced shell recreates the v0.8.5 workspace look and structure: dark v0.8.5 theme and chrome, left navigation menu, three-column workspace with centre content, and right-hand Stats panel. The current shared startup overlay remains on top of either shell.

First-pass navigation and content:

- **Workspace** (default):
  - Centre header with **TERMINAL** and **JOURNAL** tabs and session elapsed time.
  - **TERMINAL** hosts the shared terminal component with the same commands, completion, history, blocking, and notification semantics as the classic shell, styled in the v0.8.5 theme.
  - **JOURNAL** lists narrative entries in order with unseen markers and marks unseen entries seen when opened, using existing narrative commands.
- **Settings**: at least the interface selector described above, using the v0.8.5 styling.
- **Stats** panel: player money, discovered server count, hacking level/progress, active activity summary with controls to focus a background activity and to stop the active activity, and a quick-save action that saves to the `default` slot through `SaveGameService` and shows status feedback. Both activity actions submit through Core as `Actor.Ui` and are disabled while their command is in flight or unavailable for the current activity mode.
- **Focused activity**: retains the current blocking behavior and BACKGROUND/STOP actions, presented within the Enhanced workspace rather than porting the old modal dialog.
- Menu entries and pages for Study, Factions, Augmentations, Editor, Dark Web, Network Map, Botnet, Cloud Servers, Work, Training, Crime, and System dialogue are omitted in this pass.
- The classic shell's visible layout and behavior remain unchanged apart from hosting the extracted shared terminal surface.

## Architecture and ownership

### Core

- Add hardware definitions and effects to `GameContent` under a dedicated gameplay/content area:
  - `HardwareDefinition`: stable ID, name, description, price, ownership scope (`Permanent` or `Run`), prerequisites (hardware IDs), and one or more effects.
  - `HardwareOwnershipScope` enum (`Permanent`, `Run`).
  - Extensible `HardwareEffect` records: `UnlockPresentationEffect(FeatureId)` and `GrantProgressionUnlockEffect(UnlockId)`. Presentation feature IDs are opaque Core constants (`PresentationUnlockIds.EnhancedInterface = "presentation.enhanced-interface"`); Core has no WPF or presentation types.
  - `GameContent.Validate` rejects duplicate/blank IDs, missing names/descriptions, negative prices, undefined scopes, empty effect lists, invalid effect data, and duplicate/dangling/self prerequisites.
- Add `HardwareState` to Core run state holding permanent and run-scoped owned hardware sets, with effective ownership queries and snapshot capture/restore. Add hardware ownership to `GameState` and `GameSnapshot`:
  - `PurchaseHardwareCommand(string HardwareId)` returns a result with ID, price, and scope.
  - `GetHardwareCatalogQuery` returns immutable offers with metadata, prerequisites, effects, price, scope, ownership status, and availability (`Available`, `AlreadyOwned`, `MissingPrerequisites`, `InsufficientFunds`).
  - `GameView` gains an immutable `HardwareView` exposing effective owned hardware IDs and effective presentation unlock IDs so Presentation can react to unlock changes without polling queries.
  - Purchasing validates the whole operation before mutating: unknown/nonblank ID, already owned, prerequisites, then affordability. Only then deduct money once, record ownership in the upgrade's scope, emit `HardwarePurchased`, and apply effects. No upgrade-specific branches in the purchase flow.
- Effect application:
  - `GrantProgressionUnlockEffect` grants the unlock in the hardware's ownership scope (permanent hardware → permanent unlock, run-scoped hardware → run unlock) using the existing progression unlock state and `UnlockGranted` event semantics; granting an already-held unlock does not duplicate state or emit a duplicate event. Multiple effects apply independently in declared order, and all are validated before mutation.
  - `UnlockPresentationEffect` is derived from current ownership for queries/views; it does not mutate gameplay progression.
  - Restoring a snapshot restores ownership and progression directly without replaying effects. Prestige carries permanent hardware ownership and permanent progression/unlocks, and clears run-scoped hardware ownership with the run reset. Recalculation, loading, or starting a run must never duplicate an effect or unlock.
- Add Kestrel-IX to the starter hardware catalog using the values above.
- Bump `GameSnapshot.CurrentVersion` to `5` and add `SnapshotHardware(PermanentOwned, RunOwned)`. Validation rejects missing collections, blanks, duplicates, unknown IDs, and ownership in a scope that does not match the definition. Earlier snapshot versions are unsupported.

### Presentation

- Keep the WPF-free terminal backend (`CommandTerminal`, parser, catalogue, dispatcher, handlers, completion) and extract the terminal interaction surface from `ShellWindow` into a reusable view/control backed by the existing `TerminalViewModel`. Both shells host the same terminal state.
- Add a presentation settings adapter storing interface preference in JSON under `<LocalAppData>/NullByte/settings.json` with atomic writes and safe defaults. Keep it separate from `SaveGameService` and Core snapshots.
- Add an interface selection service/state used by the shell host, Settings page, and `interface` terminal command. It observes the active game (through session-aware subscriptions) to know whether Enhanced is unlocked, applies the safe fallback on startup/session replacement, and updates the displayed shell without recreating the session or terminal.
- Add terminal hardware and interface command handlers, formatting, and completion providers following existing command-group patterns (`Actor.Terminal`).
- Build Enhanced view models against the current `IGame`/`IGameSession` query/command APIs and `IDispatcher`; they must subscribe through the session so load replacement does not leave stale runtime references.
- Recreate v0.8.5 theme resources/styles/templates inside `NullByte.Presentation` (no separate resources project, no references to removed legacy projects or old Core APIs). Supporting WPF packages may be added where they serve the shell, following `Docs/WPF.md`.
- `App` remains the composition root: load settings before showing the window, keep the startup overlay shared, create the session/scripts/rules/save/terminal/settings services on reveal, and let the main window host either shell. Dispose Enhanced-shell/view-model subscriptions when the window closes.
- Core must remain independent of WPF and presentation implementation details.

## Implementation phases

1. **Core hardware model and persistence** — definitions/effects/validation, hardware state, purchase command and catalog query, `HardwareView`, Kestrel-IX content, prestige reset integration, snapshot version 5 and validation, tests.
2. **Terminal hardware and interface preference** — presentation settings store, interface selection/fallback state, `hardware`/`interface` terminal commands and completion, tests.
3. **Shared terminal and shell host** — extract reusable terminal surface, host classic/Enhanced shells, preserve session/terminal state across switches, keep classic shell behavior unchanged, tests.
4. **Enhanced interface** — v0.8.5 styling and workspace shell, Workspace Terminal/Journal tabs, Stats panel, Settings interface selector, focused-activity presentation, quick save, view-model tests.
5. **Documentation and verification** — update owning docs, run solution checks, and hand off for user visual comparison against `v0.8.5`.

## Acceptance criteria

- Hardware definitions support multiple independent effects, both ownership scopes, prices, prerequisites, and effect/prerequisite validation without per-upgrade branches in purchase/ownership flow.
- Purchase failures (unknown, owned, missing prerequisites, insufficient funds) leave money, ownership, effects, and events unchanged; success deducts currency once and records ownership.
- Permanent hardware ownership survives prestige; run-scoped ownership is cleared by prestige; both can coexist.
- Snapshot version 5 round-trips permanent and run-scoped ownership, rejects invalid snapshots, and loading does not re-apply or duplicate progression unlocks or presentation unlocks.
- Kestrel-IX is permanent, priced at $250,000, has no prerequisites or gameplay unlock, and unlocks `presentation.enhanced-interface`.
- `hardware` is unlocked by reading `n00dles`' `advert/new-cyberdeck.msg`; `hardware` and `hardware buy <hardware>` work in both interfaces; completion includes the subcommand and IDs.
- The Enhanced interface and the terminal `interface` command are unavailable until unlocked; `interface enhanced` and the Settings selector reject/disable Enhanced while locked and switch freely once unlocked.
- Interface switching preserves the active runtime, terminal output/history/input, and game state, and does not affect simulation or progression.
- Interface preference persists in presentation settings across save/load and restarts; locked or invalid Enhanced preference safely falls back to classic and normalizes to classic.
- Both shells host the same refactored terminal implementation; the classic shell keeps its current layout and behavior and the shared startup overlay is used for both.
- The Enhanced interface presents Workspace (Terminal + Journal), Settings, and Stats over existing systems, with omitted pages absent and no missing gameplay systems introduced.
- Journal marks unseen entries seen; Stats quick save saves to `default` and reports status; Stats activity controls focus background activities and stop active activities through typed commands.
- Core contains no WPF or presentation dependencies and remains within the existing project dependency rules.

## Verification and documentation

- `NullByte.Core.Tests`: hardware content validation; advert file read/events/rule/unlock; purchase lock and success/rejections/atomicity; permanent/run ownership and prestige reset; multi-effect application and idempotence; snapshot v5 capture/validation/round-trip; catalog availability and hardware view/presentation unlock derivation.
- `NullByte.Presentation.Tests`: terminal `hardware`/`interface` unlock gating, parsing, formatting, completion and rejection paths; settings load/save/defaults; interface unlock/fallback/switch persistence through session replacement; shared terminal preservation; Enhanced view models for Workspace/Journal, Stats/quick save/focus/stop, Settings; classic-shell regression tests.
- Run `dotnet restore NullByte.slnx`, `dotnet build NullByte.slnx`, `dotnet test NullByte.slnx`, and `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- Do not launch the UI from the agent; visual comparison of the Enhanced interface against `v0.8.5` is performed by the user.
- Update `Docs/ARCHITECTURE.md` (hardware slice, snapshot version 5, shared terminal/shell), `Docs/GAMEPLAY.md` (hardware economy/ownership/content), and `Docs/WPF.md` (terminal extraction, interface preference/store/fallback, Enhanced shell). Mark `Specs/HARDWARE_UPGRADES.md` as superseded for implementation by this spec.

## Open questions and risks

- No open functional decisions remain for this pass.
- Visual fidelity to v0.8.5 is bounded by implemented systems and current WPF resources; styling work may require re-adding WPF packages or recreating v0.8.5 resource dictionaries inside Presentation.
- Snapshot version 5 intentionally invalidates pre-existing development saves (no compatibility requirement).
