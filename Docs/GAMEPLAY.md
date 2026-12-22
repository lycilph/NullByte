# NullByte Gameplay, Progression and Narrative

**Status:** Agreed target model. Stages 2 and a thin Roslyn scripting validation slice implement the playable network/filesystem/hacking/clock slice, terminal shell and script host described under "Implemented gameplay slice"; a narrow narrative slice implements one event-driven rule, the narrative log and the terminal journal; a narrow progression unlock slice implements unlock state, the first-scan rule, the `connect` gate and unlock persistence; a narrow persistence slice implements save snapshots, JSON slot save/load adapters, session runtime replacement and terminal `save`/`load`; a narrow study activity slice implements university courses, fixed-step tuition/XP, focused/background modes and the focused blocking presentation; a factions/augmentations/prestige slice implements invitations, joining, hacking faction work, augmentation offers/purchases, derived modifiers and in-place prestige; a hardware-upgrades slice implements purchasable permanent/run hardware effects and the Kestrel-IX cyberdeck unlock for the Enhanced interface; a JSON content slice implements the `Content/` manifest, strict loading/validation of authored narrative, study, faction, augmentation, hardware, balance and network/seed definitions into Core setup. The rest of progression/narrative and remaining systems below land in later rewrite stages. The full rationale and signatures are in `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` section 8.

## Implemented gameplay slice (stage 2 + scripting slice)

### Starter world

`GameSetup.Starter` defines the home server `home` plus `n00dles`, `kiosk-04`, `campus-wifi` and `foodnstuff`. Home links to `n00dles`, `kiosk-04` and `campus-wifi`; `n00dles` links to `foodnstuff`. The home server is seeded with `readme.txt`, `notes/boot.txt` and `scripts/hello.cs`; `n00dles` carries the hardware advert `advert/new-cyberdeck.msg`. A custom `GameSetup` can supply other servers, links, seeded files, starting directory/experience, balance values and a random seed.

### Network and location

- `scan` discovers every server directly connected to the current server and reports neighbors. Scanning again only reports already-discovered neighbors.
- `connect <server>` requires the `unlocks.remote-connect` unlock plus a target that is discovered and directly connected to the current server. A fresh run starts without the unlock; the first scan grants it (see "Progression unlock (narrow slice)"). Connecting resets the working directory to the root. `home` returns directly to the home server, resets the working directory and remains available while `connect` is locked.
- Scanning discovers neighbors; server details and network overview are read through Core queries and only expose discovered servers.

### Virtual filesystem

Each server has an in-memory slash-separated filesystem with directories and files, flat normalized paths up to 8 segments and 256 characters, and a root directory. Paths never touch the host filesystem. Relative paths (`.`, `..`) resolve against the player's current directory on the current server.

- `write <path> [text]` creates or replaces a file; parent directories must exist.
- `mkdir <path>` creates one directory under an existing parent.
- `cd [path]`, `pwd`, `ls [path]` and `cat <path>` inspect and change location/files. `cat` dispatches `ReadFileCommand`, returning the file content and emitting `FileRead(Hostname, Path)`.
- `rm [-r] <path>` deletes a file, an empty directory, or recursively a directory. The root and the current working directory's ancestors cannot be deleted.

Mutations emit `FileCreated`, `FileModified` or `FileDeleted`; directory changes emit `WorkingDirectoryChanged`.

### Hacking and skills

- `hack [threads]` starts a timed operation against the current server if the server has money and base difficulty, the player meets its required hacking level, and threads are between 1 and 1024. The terminal waits for the operation to complete or be canceled and returns the formatted result, blocking further terminal commands until it resolves.
- Operation duration comes from `HackingFormulas` using hacking level, required level and security. Active operations are visible with elapsed time, duration and progress.
- On completion, a deterministic seeded roll decides success. Success steals a percentage of server money, increases security and grants full hacking experience; failure grants a quarter of the experience and leaves money/security unchanged.
- Hacking experience accumulates and derives hacking level through the logarithmic skill formula. Crossing a level threshold emits `SkillLevelGained`.
- Operations carry the initiating actor as owner. `cancel <id>` cancels one owned operation and `cancel` cancels all operations owned by the terminal actor; canceled operations never complete.
- Balance values are authored in `Content/balance.json` and loaded into Core `BalanceConfig`; non-finite values, negative values and out-of-range multipliers are rejected during setup validation instead of failing later inside formulas.

### Simulation controls

Speed can be set from 0.1 to 100 with `speed <multiplier>`; `pause` and `resume` control the clock. Elapsed real time is applied at the previous speed before a speed/pause command runs. Paused time is ignored, and timed operations only advance with fixed simulation steps.

### Study activity (narrow slice)

- Core `GameContent` records define two university facilities and two hacking-focused courses loaded from `Content/study.json`: `rothman-university` (1× XP, 1× cost) and `summit-university` (2× XP, 3× cost); `computer-science` (free, 0.5 hacking XP/s, Rothman only) and `algorithms` ($40/s, 2 hacking XP/s, both facilities). IDs are matched case-insensitively; `GetStudyCatalogQuery` reports focused effective costs/XP for each eligible offer. Old charisma courses (`management`, `leadership`) are deferred until the general multi-skill model exists.
- `StartStudyCommand(course, facility?, mode?)` rejects an existing activity (`activity-already-running`), invalid mode (`activity-invalid`), unknown/disallowed course or facility (`activity-definition-not-found`) and unaffordable one-second tuition (`insufficient-funds`) before mutating or emitting events. An omitted facility picks the cheapest eligible one; a successful start emits `ActivityStarted` and begins at zero elapsed/tuition/XP. Study runs indefinitely until stopped or unaffordable.
- Fixed simulation steps advance study after timed operations. Each step charges `costPerSecond × facilityCostMultiplier × ClassCostMultiplier × stepSeconds` (full rate in both modes) and awards `hackingXpPerSecond × (course cost > 0 ? facilityXpMultiplier : 1) × ClassExperienceMultiplier × modeFactor` (1 focused, `UnfocusedRewardFactor` 0.8 background). If the player cannot afford a full step, the activity stops without charging or awarding that step and emits `ActivityStopped(InsufficientFunds)`. Crossing a hacking level emits `SkillLevelGained`.
- `StopActivityCommand` clears the activity and emits `ActivityStopped(Stopped)`; idle stop rejects `no-active-activity`. `SetActivityModeCommand` validates mode (`activity-mode-invalid`) and active state (`no-active-activity`), updates future rewards without changing elapsed/totals, is idempotent, and emits no event; the mode change is visible immediately in `GameView.Activity`. Pause freezes activity advancement and speed scales fixed steps.
- Terminal commands: `study` lists courses/offers, `study <course> [facility]` starts focused study (IDs or display names; Tab completes course IDs and eligible facility IDs), `activity` displays active details, `focus` returns a background activity to focused mode and `stop` stops the active activity. `SkillLevelGained` maps to the existing level notification and insufficient-funds `ActivityStopped` maps to a system notification.
- While a focused activity is active, the WPF shell blocks terminal input and replaces the input row with a read-only focused-activity panel containing activity details and only `BACKGROUND` and `STOP` actions. `BACKGROUND` submits `SetActivityModeCommand(Background)` and `STOP` submits `StopActivityCommand` as `Actor.Ui`; buttons disable while in flight and show rejection text on failure. The panel hides and terminal focus returns through view updates when the activity becomes background, stops or auto-stops. Terminal input draft/completion/history are blocked and preserved while focused.
- Save snapshots include optional active activity state (kind, course/facility or faction/work kind, mode, elapsed, tuition paid, XP gained, reputation gained); restore keeps the exact mode/progress and continues with that mode's reward factor. A restored focused activity immediately enters the blocked presentation. Older snapshot versions are rejected without migration.

### Scripting (validation slice)

- `run <path>` loads a C# script from the current server's virtual filesystem relative to the current directory and starts it in the background off the game loop with Roslyn. The command returns immediately so the terminal stays usable; output lines, compilation diagnostics and runtime failures arrive asynchronously as terminal notifications.
- Scripts are top-level C# statements with `nb` (`IScriptApi`): `nb.Print(message)`, `await nb.GetPlayerAsync()` and `await nb.HackAsync(threads = 1)`.
- Every script call routes through Core commands/queries with `Actor.Script(scriptId)`. `HackAsync` starts a hack against the current server as that actor and waits for its timed completion event before the script continues; this waits inside the script without blocking the terminal or other scripts. Ordinary command rejections surface as `ScriptApiException` with the Core rejection code.
- Canceling a script run stops waiting and cancels all operations owned by that script without producing completion rewards. Uncaught script errors and rejections cancel the script's operations and fail the run.
- The starter home server contains `scripts/hello.cs`, which prints the player profile and either hacks the current server or reports why the hack was rejected. RAM costing, arguments, editor/language services and the wider script API are deferred to later scripting work.

### Narrative (narrow slice)

- Core content records define narrative entry definitions and templates loaded from `Content/narrative.json`; `GameSetup.Content` carries the `GameContent` catalog loaded by the Presentation adapter. The starter catalog defines `entries.first-hack` with the template `"First successful breach on {TargetHostname}. Something is listening back."`. JSON content is authoritative; Core no longer carries in-code starter catalogs or setup defaults.
- One C# rule, `rules.first-successful-hack` with permanent scope, matches `HackCompleted` events where `Succeeded` is true from the event payload only. `ProgressionRuleService` subscribes to the event stream off-thread and submits `ApplyRuleCommand` as `Actor.System`; the loop applies the rule at most once per scope, renders the template using the triggering event, appends an unseen entry and emits `RuleApplied` then `NarrativeEntryAdded`. Unknown rules reject with `rule-not-found`; missing content rejects with `narrative-entry-not-found` before any mutation.
- `GameView.Narrative` exposes the ordered log entries with numeric entry ID, definition ID, rendered text, scope and `Seen` flag. `MarkNarrativeSeenCommand` marks an entry seen; a missing entry rejects with `narrative-entry-not-found`. `GameSetup` validates non-empty unique entry IDs and non-null templates.
- The terminal emits a `Narrative: <text>` system notification for new entries without marking them seen. `journal` lists entries in order, prefixes unseen entries with `[new]`, and then marks each listed unseen entry seen as `Actor.Terminal`. The Presentation composition root attaches the rule service to the session.

### Progression unlock (narrow slice)

- Unlocks are flat C# string constants. `UnlockIds.RemoteConnect` is `"unlocks.remote-connect"` and `UnlockIds.HardwareCommand` is `"unlocks.hardware-command"`. `ProgressionState` keeps permanent and run unlock sets; `IsUnlocked(id)` is an ordinal lookup over both. `GameSetup.InitialUnlocks` seeds fresh-run run unlocks after validation; `GameSetup.Starter` seeds none.
- `GrantUnlockEffect` is handled by `ApplyRuleCommand`. Effects are validated before mutation (non-blank unlock IDs and existing narrative definitions), then the rule completes and emits `RuleApplied`, followed by each effect in declared order. A newly effective unlock emits `UnlockGranted(id, scope)`; granting an ID already held in either scope adds it to the rule's scope set without emitting a duplicate event.
- The permanent rule `rules.first-scan` matches `ServersDiscovered` using only the event payload and grants `unlocks.remote-connect`, then appends the permanent `entries.first-scan` narrative entry with the template `"You have opened the door to a wider world, you can now <connect> to other servers."`. Its effects apply in order, emitting `RuleApplied`, `UnlockGranted` then `NarrativeEntryAdded`. `ProgressionRuleService` submits it as `Actor.System`; rule application remains asynchronous on a later loop iteration.
- The permanent rule `rules.read-hardware-advert` matches `FileRead` for `n00dles` path `advert/new-cyberdeck.msg` using only the event payload and grants `unlocks.hardware-command`, then appends the permanent `entries.hardware-advert` narrative entry pointing the player to the terminal hardware catalogue. Reading the advert with `cat` triggers the rule; repeated reads do not duplicate the unlock or entry.
- `GameView.Progression` exposes the sorted immutable union of effective unlocked IDs. While `unlocks.remote-connect` is absent, the terminal treats `connect` as an unknown command and omits it from `help`; once unlocked, the normal handler and help line return. The unlock message reaches the user through the rule's narrative entry: `NarrativeEntryAdded` maps to a `Narrative: <text>` system notification and journal entry, while `UnlockGranted` has no separate terminal notification. Repeating a completed rule emits nothing; granting an ID already held in either scope emits no `UnlockGranted` but still completes the rule and applies its other effects. Core `ConnectCommand` also validates the unlock on the loop and rejects with `unlock-required` (after blank-hostname `invalid-target`) before target checks, mutation or events. The terminal likewise hides `hardware` and its help/completion until `unlocks.hardware-command` is granted, and Core `PurchaseHardwareCommand` rejects with `unlock-required` before availability checks or mutation.
- Save snapshots persist both unlock sets and restore them without re-applying `InitialUnlocks`. Validation rejects missing unlock collections, blank IDs and duplicates within a scope; the same ID may appear in both scopes.
- Accepted limitation: because rule application is asynchronous, a save captured after `scan` discovers servers but before `rules.first-scan` is applied can restore locked with all neighbors already discovered; repeated scans emit no new `ServersDiscovered`, so `connect` remains unavailable in that restored state.

### Factions, augmentations and prestige (slice)

- Core `GameContent` carries `Factions` and `Augmentations` catalogs authored in `Content/factions.json` and `Content/augmentations.json`. Starter factions are `test-lab` (no requirements, immediately invited), `ghostline`, `nightwatch`, `redline`, `blackice-circle` and `null-order`, each with a flat `FactionRequirements(HackingLevel, Money, InstalledAugmentations)`, enemies and work kinds. Starter factions offer only `Hacking` work and the slice accepts only `Hacking` work. Starter augmentations use typed `AugmentationModifier` multipliers (`HackingSkill`, `HackingExperience`, `HackingChance`, `HackingSpeed`, `HackingMoney`, `FactionReputation`), prerequisites, seller factions, price/reputation costs and repeatability; `neuroflux-governor` is repeatable. JSON shape validation and `GameContent.Validate` reject unknown duplicate/missing fields, unknown enemies/sellers/prerequisites, duplicate IDs, non-positive effects, negative requirements/costs and non-repeatable augmentations without a seller.
- `FactionState` keeps run-scoped invitations, membership and reputation plus permanent favor. `FactionRules` evaluates requirements on the loop against effective (augmentation-modified) hacking level, money and distinct installed augmentation count; enemy membership blocks invitations and joining. New runs invite eligible factions (including requirement-free factions) through the run-reset module described under prestige; startup invitations are applied as bootstrap state, while prestige emits `FactionInvited` for each fresh-run invitation. A repeatable `rules.evaluate-faction-invitations` rule matches relevant events (`HackCompleted` success, `MoneyEarned`, `SkillLevelGained` for hacking, `AugmentationInstalled`, `PrestigeCompleted`), applies `EvaluateFactionInvitationsEffect`, completes no persistent flag, and is a no-op when no faction becomes eligible; newly eligible factions emit `RuleApplied` then `FactionInvited`. `JoinFactionCommand` requires a known faction (`faction-not-found`), an invitation (`faction-invitation-required`), and no enemy membership (`faction-enemy-membership`), then emits `FactionJoined`. `GetFactionsQuery` returns immutable standings, requirements text, work kinds and enemies.
- `StartFactionWorkCommand(faction, workKind=Hacking, mode=Focused)` validates no active activity (`activity-already-running`), mode (`activity-invalid`), hacking-only/offered work (`faction-work-unavailable`), faction (`faction-not-found`) and membership (`faction-membership-required`), then starts one `ActivityKind.FactionWork` activity and emits `ActivityStarted` with faction/work payload. Fixed steps award hacking XP and faction reputation from pure `FactionFormulas` rates using hacking level, favor bonus, mode factor (1 focused, `UnfocusedRewardFactor` background), `FactionWorkReputationPerSecond`/`FactionReputationSkillDivisor`/`FactionReputationMultiplier`/`FactionWorkExperiencePerSecond` and installed `HackingExperience`/`FactionReputation` modifiers; the active activity view tracks elapsed, reputation and XP gained. Stop/mode commands work for both study and faction work. Terminal commands are `factions`, `factions info <faction>`, `factions join <faction>`, and `factions work <faction> [hacking]`; the focused activity panel displays `FOCUSED · FACTION WORK` with the faction name, reputation/XP details and the same BACKGROUND/STOP actions.
- `GetAugmentationCatalogQuery` builds immutable offers with resolved seller (joined seller preferred by reputation; otherwise first listed seller), queue-adjusted price and reputation requirement, prerequisites, effects, installed/queued counts, availability (`Available`, `AlreadyOwned`, `NeedsFactionMembership`, `MissingPrerequisites`, `NeedsReputation`, `NeedsMoney`) and favor-conversion preview. `PurchaseAugmentationCommand(id, faction?)` validates seller membership/sale (`augmentation-faction-membership`, `augmentation-not-sold-by-faction`, `augmentation-no-seller`), already owned, prerequisites installed or queued, reputation and funds before subtracting money, queueing the augmentation and emitting `AugmentationPurchased`. Prices grow by `AugmentationPriceMultiplier`, `AugmentationQueuePriceGrowth` per total queued purchase, and `RepeatableAugmentationCostGrowth` per owned/queued repeatable level; repeatables are sold by any joined faction and grow their reputation requirement similarly. `AugmentationModifiers.Calculate` multiplies installed effects by level; queued augmentations do not apply until installed.
- Installed modifiers feed the existing formulas: `HackingSkill` scales derived hacking level, `HackingExperience` scales hacking and study XP, `HackingChance` scales hack chance, `HackingSpeed` shortens hack duration, `HackingMoney` scales hack amount, and `FactionReputation` scales faction work reputation. The study catalog query reports augmented XP rates.
- `InstallAugmentationsCommand` rejects an empty queue (`no-queued-augmentations`). Otherwise an internal run-reset module owns the permanent/run boundary: it installs every queued augmentation (raising repeatable levels), increments the install count, converts current reputation to permanent favor through `FactionFormulas.ConvertReputationToFavor` (`FavorReputationBase` 500, `FavorReputationGrowth` 1.02 cumulative thresholds), constructs a fresh run and applies the permanent carry. Player money/XP/location, network money/security/discovery, non-home files, activities, operations, run unlocks/rule completions/narrative entries, faction invitations/membership/reputation and random state reset; installed augmentations, install count, faction favor, home-server files/directories, permanent rule completions/unlocks/narrative entries/seen flags and fresh-run initial unlocks carry over. Simulation speed/pause stay as set. The module returns ordered events: `OperationCanceled` for each active operation, `AugmentationInstalled` per queued item, `PrestigeCompleted` and `FactionInvited` for every eligible fresh-run faction, including requirement-free factions. Terminal `install` validates queued augmentations through the catalog query, cancels and awaits running scripts, sends the command and reports the installed names plus the new run.
- Save snapshots version `4` capture and restore faction standing (all content factions with invited/joined/reputation/favor), augmentation installed levels/queue/install count and faction-work activity fields; validation rejects missing/unknown/duplicate entries, invited-and-joined, negative standing, bad levels, and non-repeatable augmentations owned or queued more than once.

### Hardware upgrades and Enhanced interface (slice)

- Hardware definitions are authored in `Content/hardware.json` and loaded into Core `GameContent.Hardware` with a stable ID, name, description, price, permanent/run ownership scope, prerequisite IDs and a non-empty list of independent `kind`-discriminated effects. Effects are presentation unlocks (`UnlockPresentationEffect`) and progression unlocks (`GrantProgressionUnlockEffect`); presentation feature IDs are opaque Core constants (`PresentationUnlockIds.EnhancedInterface = "presentation.enhanced-interface"`). Validation rejects blank/duplicate IDs, missing names/descriptions, negative prices, undefined scopes, empty/invalid effects, and blank/duplicate/self/dangling prerequisites.
- The starter catalog contains `kestrel-ix` (**Kestrel-IX**), a permanent $250,000 operator cyberdeck with no prerequisites. Its only effect unlocks the Enhanced interface presentation feature; it grants no extra gameplay unlock in this pass. Buying it does not switch interfaces automatically.
- `PurchaseHardwareCommand(HardwareId)` validates unknown/blank ID, already owned, prerequisites, affordability and effect data before mutating; success deducts the price once, records ownership in the upgrade's scope, emits `HardwarePurchased`, and applies progression effects in declared order. A progression unlock is granted in the hardware scope and emits `UnlockGranted` only if not already held in either scope. Free presentation unlocks are derived from ownership for queries/views and never mutate progression. `GetHardwareCatalogQuery` reports offers with metadata, prerequisites, effects, price, scope, ownership and availability (`Available`, `AlreadyOwned`, `MissingPrerequisites`, `InsufficientFunds`); `GameView.Hardware` exposes effective owned hardware and presentation unlock IDs.
- Prestige carries permanent hardware ownership and permanent unlocks and clears run-scoped hardware ownership and run unlocks; restoring a snapshot restores ownership directly without replaying effects. Save snapshot version `5` adds `SnapshotHardware(PermanentOwned, RunOwned)` and validation rejects missing collections, blanks/duplicates, unknown IDs and scope mismatches; earlier versions are unsupported.
- Terminal `hardware` becomes available after reading the `n00dles` advert `advert/new-cyberdeck.msg`; it lists every upgrade with ID, name, description, price, scope, prerequisites, effects and status (including owned). `hardware buy <hardware>` accepts IDs or display names case-insensitively as `Actor.Terminal` and reports the purchase. Completion offers `buy` and hardware IDs. Both interfaces share the terminal.
- Interface selection is a free presentation preference stored separately from save snapshots under `<LocalAppData>/NullByte/settings.json` with safe classic defaults and atomic writes. Enhanced is available only while the active game owns a hardware upgrade granting `presentation.enhanced-interface`. The terminal `interface` command becomes available once a hardware presentation unlock is owned (Kestrel-IX); it lists classic/Enhanced with current/locked status and `interface classic|enhanced` switches or rejects while locked; completion offers both names. Settings in the Enhanced interface disables Enhanced with a Kestrel-IX requirement hint while locked. If a stored Enhanced preference is no longer unlocked at startup or after session replacement/load, the effective interface falls back to classic and the stored preference is normalized to classic; switching preserves the runtime, terminal state and gameplay state.

### Persistence (validation slice)

- `save` saves to slot `default`; `save <slot>` saves to the named slot. `load` and `load <slot>` load the same way. Slot names are 1–32 characters from `[A-Za-z0-9_-]`; invalid names return a terminal error and perform no I/O. Saves live at `<LocalAppData>/NullByte/saves/<slot>.json`. Success returns a system confirmation line; write and load failures return error lines and leave the game running.
- Saved state covers player money/XP/location and discovered servers, per-server money/security, all virtual files and directories, the active study or faction-work activity when present, faction invitations/membership/reputation/favor, installed/queued augmentations and install count, permanent and run-scoped hardware ownership, narrative entries and seen flags, completed rules for both scopes, permanent and run unlocks, the next narrative ID, random generator state and clock elapsed/speed/paused state. Static network topology, definitions, balance and content come from the authoritative `Content/` setup loaded at startup (the same loaded setup is used for fresh runs and save restoration). Snapshot versions `1`–`4` are unsupported; there is no migration.
- Active timed operations and in-flight scripts are not saved. Saving while an operation is active succeeds; a loaded runtime starts with no active operations. Loading constructs the replacement first; a failed load leaves in-flight scripts and operations untouched. Once the replacement is ready, loading cancels and awaits in-flight scripts before swapping runtimes, so no script or timed operation crosses a load boundary.
- Loading validates the version and snapshot shape before exposing a replacement runtime. A missing slot, malformed JSON, unsupported version or invalid snapshot returns an error and leaves the current runtime unchanged; a successful load swaps the runtime in the active session so terminal commands and views continue against the restored state. Event sequence numbers restart at the replacement runtime.
- Save migration, old-save compatibility, autosave, startup auto-load and slot UI are not implemented.

## Target model

### State split

Mutable progression state is divided into permanent and run-scoped containers:

| `PermanentState` (survives prestige) | `RunState` (replaced on prestige) |
|---|---|
| Installed augmentations and install count | Player money, skills and current server |
| Faction favor | Network, servers and filesystem (except carried home files) |
| Permanent hardware ownership | Run-scoped hardware ownership |
| Purchased program IDs | Botnet and current activity |
| Home-server files and directories | Employment and company reputation |
| Permanent rule completions and unlocks | Faction invitations, membership and reputation |
| Permanent narrative entries, seen flags and discoveries | Run rule completions and unlocks |
| Completed dialogue entries and recorded choices | Queued augmentations, pending scenes and run narrative entries |
| | Random state and progression mode |

Prestige is an in-place command on the loop: install queued augmentations, increment the install count, convert faction reputation to favor via the balance formula, and replace `RunState` with a fresh run constructed from catalogs and the initial network. Only permanent data and carried home files survive.

## Unlocks

- Unlocks are flat string IDs declared as C# constants.
- `IsUnlocked(id)` checks the permanent and run unlock sets; there are no capability catalogs, unlock conditions, systems or milestones.
- Fresh runs grant initial unlocks. Freeplay pre-grants every unlock at run creation, so gameplay checks do not branch on mode.
- Unlock display metadata and journal/guide entries live in JSON; the guide derives from the current unlocked set.
- Presentation feature IDs (such as `presentation.enhanced-interface`) are derived from hardware ownership and are separate from gameplay unlock IDs; unlocking an interface never grants gameplay progression.

## Unified rules

Progression and narrative share one C# rule list:

```csharp
public enum ProgressionScope { Run, Permanent }

public sealed record ProgressionRule(
    string Id,
    ProgressionScope Scope,
    Func<GameEvent, bool> Matches,      // event payload only; safe off-thread
    Func<GameState, bool>? CanApply,    // optional loop-thread check
    ImmutableArray<RuleEffect> Effects);
```

Effects are a small closed set: `GrantUnlock`, `LogEntry`, `QueueDialogueScene`, `RecordDiscovery`, `EvaluateFactionInvitations`.

Flow:

1. The loop applies a transition and publishes events.
2. An Rx subscriber evaluates `Matches` on each event without touching mutable state.
3. For matching rules it submits `ApplyRuleCommand(ruleId, triggeringEvent)` with `Actor.System`.
4. On a later iteration the loop checks completion for the rule's scope and `CanApply`, renders templates from event/state, and applies all effects as one command.

Content IDs referenced by rules live in JSON; triggers, effects and state predicates stay in C#.

## Narrative log and dialogue

- Messages and discoveries append immutable entries to one log with a scope and `Seen` flag. `MarkNarrativeSeenCommand` sets seen. No delivery queue, synthesized delivery IDs or acknowledgement sets.
- Discoveries are recorded into permanent state by rule effects when file-derived events match.
- Dialogue is authored JSON trees (entries, nodes, replies) with no conditions, additions or requirement fields. Rule effects queue scenes; commands record choices, advancement and completion. Completed entries/choices are permanent; queued scenes are run-scoped.

## Systems

| System | Model |
|---|---|
| Skills | Accumulated XP; pure level/XP formulas plus augmentation modifiers in `SkillRules`; emit a level-gain event when derived level changes. |
| Activities | JSON courses, training, facilities, companies/careers/ranks, crimes and faction work mapped directly to Core records. Current activity and employment are run state; fixed steps award XP, money and reputation; promotion is a pure check of skills/reputation; crimes use run random state. |
| Factions | JSON definitions with flat typed requirements, enemies and work kinds. Invitations run on the loop via `FactionRules` through a rule effect. Reputation is run-scoped; favor permanent; joining checks enemies. |
| Augmentations and prestige | JSON catalog with typed effect multipliers, prerequisites, sellers, price/reputation, repeatability. `PurchaseAugmentationCommand` queues; `InstallAugmentationsCommand` performs prestige. Modifiers are pure derived values; offer views are queries. |

## Content

JSON files under `Content/` with a small `manifest.json` are loaded and validated by the Presentation `ContentLoader` adapter into immutable Core catalogs and setup. JSON currently holds narrative log entries/templates, study facilities and courses, faction and augmentation definitions, hardware definitions and effects, balance values, and the starter network and seeded files; triggers, state checks and effects remain C# rules referencing content IDs. The loader rejects malformed/missing files, duplicate keys, unknown properties, missing collections, invalid enum values, unrooted path escapes and Core validation errors, and the application fails fast when content cannot be loaded. Core no longer carries in-code starter content, setup, balance defaults or `Starter` fixtures. Unlock metadata/guide entries, discoveries, dialogue trees, programs and general activity definitions remain deferred until their record types and systems exist. No old-content compatibility is required.

## Removed concepts

Generic `GameCondition` trees, fact payload filters, capability/system/milestone catalogs, `IFactsProcessor` pipelines, narrative delivery queues/acknowledgement sets, dialogue condition fields, the hardcoded journal guide and the save/session-swapping prestige flow.
