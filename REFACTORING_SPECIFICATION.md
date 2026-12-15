# NullByte Refactoring Specification

Naming vocabulary (§3–§9), file organisation (rule 6) and folder/namespace
organisation (§11), with the combined phase-2 rename programme in §10.

## Purpose and status

This document settles the naming vocabulary for each project/layer of the
solution: what each kind of type, member, namespace and folder is called, what
a name means where it appears, and which names collide across layers.

**Status: complete.** Phase 2 has been executed on `refactor/vocabulary`:
the rename batches (§10.1–§10.7) and the §10.8 file-organisation splits are
implemented and committed per project (see DECISIONS ##54). The §12
documentation consolidation remains a separate docs-only batch (DOC-4) and
is not part of this close-out. The per-section inventories below describe
the pre-refactoring state at audit time (baseline `bef87837`); the
glossaries and checkpoint decisions are the settled vocabulary now in
effect.

**Baseline refresh (2026-12-15, against `master` `bef87837`):** this
specification was originally audited against an earlier `master`. The
inventories, file counts and status claims below have been re-checked
against current `master`, which since the original audit has completed
M8 (progression/capabilities, the journal, persistence hardening —
`M8_SPECIFICATION.md` v1.1, DECISIONS ##51–53) and added two root
specifications (`NETWORK_MAP_SPECIFICATION.md`,
`SCRIPT_COMMUNICATION_SPECIFICATION.md`). The checkpoint decisions stand;
addenda recording post-audit vocabulary are marked “(2026-12-15 update)”.
All phase-2 renames in §10 were re-verified still pending on `master`
(no batch has been executed yet).

Governing constraints (agreed before the audit):

- All production projects and their public contracts are in scope; tests and
  documents are in scope where they encode vocabulary
  (e.g. `DECISIONS.md`, `CODEBASE.md` terms).
- Public API names may break. The persisted save format and content identity
  must not break: a proposed rename that would change a serialized name
  requires an explicit migration, following the existing ordered
  save-migration pipeline, or is rejected.
- One decision checkpoint per project: findings and proposed vocabulary are
  approved per project before the audit moves on.

Related documents: `ARCHITECTURE.md` (boundaries and the Fact/Event/Command
distinction), `CODEBASE.md` (source map), `DECISIONS.md` (recorded decisions),
`WPF_CONVENTIONS.md` (Presentation conventions), `AGENTS.md` (test naming).

## How to read this specification

Each project section (§3–§9) contains:

- **Inventory** — what actually exists today (types, namespaces, patterns).
- **Glossary** — the settled vocabulary: term, meaning, naming pattern,
  canonical example.
- **Overlaps and decisions** — collisions found, and the disposition of each:
  *rename*, *keep and disambiguate*, or *keep as-is*. Decisions are recorded
  here and, where architectural, also in `DECISIONS.md`.

Conventions used below: `<Concept>` is a gameplay/project noun (e.g.
`Botnet`, `Server`); suffixes are written exactly as they appear in code.

## Cross-cutting rules (ratified per project in §3–§9)

1. A suffix names the *role* of a type, not its implementation technique.
   The same suffix in two projects must mean the same role, or the project
   section must say why it differs.
2. Prefixes that mark scope (`Game…`) are settled once, in the first project
   section that needs them, and reused afterwards.
3. Stable string vocabularies referenced by authored content or saves
   (fact IDs, content IDs, save keys) are frozen once shipped; renaming the
   C# constant does not rename the string, and renaming the string is a
   content/save migration, not a refactor.
4. Transitional vocabulary (explicitly temporary, e.g. M7 program IDs
   pending the M8 capability system) is marked as such in its project
   section, with the milestone that replaces it.
5. Role-suffix candidates to be settled project by project: `State`,
   `Definition`, `Catalog`, `Config`/`Configuration`, `Provider`,
   `Factory`, `Service`, `Coordinator`, `Registry`, `Context`, `Result`,
   `Outcome`, `View`/`ViewModel`, `Session`, `Event`, `Fact`, `Command`,
   `Query`, `Handler`, `Model`, `Dto`.
6. **File organisation (hybrid rule, decided after the §3–§9 audit).**
   One main type per file, named after that type, is the default. Current
   state on `master` (2026-12-15 recount, brace-depth count): 441
   production `.cs` files, of which ~105 contain ≥2 top-level types.
   Sanctioned
   exceptions, kept grouped: (a) DTO/record banks that together form one
   schema (`SaveGameDtos.cs`, `GameSaveSnapshot.cs`, `PersistedScriptValue.cs`,
   `GameQueryViews.cs`); (b) polymorphic hierarchies declared as a set
   (`GameCondition.cs`, `ConditionDefinition` neighbours); (c) tiny
   companion types (enums, result records) beside their main type when the
   file stays small (`EditorWorkspaceViewModel.cs` header enums,
   `ScriptActionResults.cs`); (d) nested/private types, which stay nested.
   Split when: the file name does not match its main type
   (`CoursePageViewModel.cs` also hosting `StudyPageViewModel`/
   `TrainingPageViewModel`; `ActivityDefinitions.cs` hosting
   `Activity`/`ActivityState`/`Employment`; `ScriptProgressionApi.cs`
   hosting the Factions and Augmentations APIs); unrelated substantial
   types share a file (`BuiltIn.cs`/`Scripts.cs` terminal routines are
   the borderline case — one category, nine behaviours); or a
   multi-class file exceeds roughly 250 lines (`ActivityQueries.cs`,
   18 types/257 lines on `master`, now over the threshold;
   `JournalViewModel.cs`, 316 lines hosting `JournalViewModel` +
   `JournalGuideEntryViewModel`, follows the view-model/item bank
   pattern of e.g. `CloudServersViewModel.cs` and is borderline).
   Splits are phase-2
   *organisation*, sequenced with or after the per-project rename batch
   (§10), never mixed into a rename diff.

---

## 3. NullByte.Domain

Domain owns live game state, synchronous gameplay rules and typed facts. It
must not know about presentation, persistence technology, or authored-content
schemas (`AGENTS.md`, `ARCHITECTURE.md`).

### 3.1 Inventory (50 .cs files, 10 folders + root)

Folders/namespaces: root (`GameState`), `Activities`, `Botnets`, `Facts`,
`Files`, `Gameplay`, `Narrative`, `Networking`, `Players`, `Progression`,
`Simulation`. (2026-12-15 update: `Narrative/` holds
`DialogueHistoryState`; the original audit predates it.)

Type groups found:

| Group | Types | Shape today |
|---|---|---|
| Aggregate root | `GameState` | Mutable class; owns `Player`, `Network`, `VirtualFileSystem`, `Botnet`, `ActivityState`, `Employment`, `FactionState`, `AugmentationState`, `GameProgressionState`, `DialogueHistoryState` |
| Live entities / state holders | `Player`, `PlayerSkills`, `Network`, `Server`, `Botnet`, `BotnetNode`, `VirtualFileSystem`, `Activity`, `ActivityState`, `Employment` (→ `EmploymentState`, D-2), `FactionState`, `AugmentationState`, `GameProgressionState`, `DialogueHistoryState`, `WorkingDirectory` | Mutable sealed classes |
| Strongly typed identity | `ServerId` | Readonly struct wrapping `Guid` |
| Static data (runtime representations of authored content) | `CourseDefinition`, `FacilityDefinition`, `JobRankDefinition`, `CareerDefinition`, `CompanyDefinition`, `CrimeDefinition`, `FactionDefinition`, `FactionRequirements`, `AugmentationDefinition`, `BalanceConfig` (phase-2 names per D-1: bare concept names) | Immutable records |
| Validated collections of static data | `ActivityCatalog`, `FactionCatalog`, `AugmentationCatalog` | Immutable classes with `Empty`, `TryGet`, `Get` |
| Published effect keys | `AugmentationModifier` (enum; phase-2 rename to `AugmentationEffectKind`, D-8) | Keys of `AugmentationDefinition.Effects` |
| Formulas | `SkillFormulas`, `ServerOperationFormulas`, `BotnetFormulas`, `ActivityFormulas`, `CloudServerFormulas` | Sealed classes over `BalanceConfig` |
| Mechanics / outcomes | `ServerActionMechanics`; `ServerHackOutcome`, `GrowOutcome`, `WeakenOutcome`, `BackdoorOutcome` | Stateless transitions; immutable outcome records |
| Facts | `IGameFact` + 14 `*Fact` records; `GameFactIds` (stable string IDs); `GameFactPayloadSchemas`; `DiscoveredServer` payload record | Immutable records, past-tense names |
| Simulation boundary | `IGameSimulation.Advance(state, elapsed)` returning `IReadOnlyList<IGameFact>`; `GameSimulation` | Synchronous, returns facts |
| Enums | `SkillKind`, `ActivityKind`, `ActivityMode`, `ActivityLifecycle`, `FactionWorkKind`, `BotnetUpgradeKind`, `ServerPort`, `ProgressionMode`, `FileChangeKind`, `FileSystemEntryKind` | — |
| Transitional (M7, pre-M8) | `ProgramIds` constants owned by Domain `Player.OwnedProgramIds` | Marked temporary in code and docs; still live on `master` for purchased-program → port mapping and save persistence, alongside (not instead of) the M8 capability system (2026-12-15 update, D-10) |
| Assembly marker | `DomainAssemblyMarker` | **Namespace is `NullByte.Core` although the file lives in Domain** |

### 3.2 Glossary (settled)

| Term / pattern | Meaning in Domain | Naming rule |
|---|---|---|
| `GameState` | The aggregate root: the live, mutable world for one run | The *only* type allowed to be called simply “state of the game”. Sub-state holders are `<Concept>State` (below) |
| `<Concept>State` | A mutable state holder owned by `GameState` (`ActivityState`, `EmploymentState`, `FactionState`, `AugmentationState`, `GameProgressionState`, `DialogueHistoryState`) | Suffix `State` = mutable, player/run-scoped, owned by the aggregate, with no identity of its own (decision D-2). Entity-like aggregates keep bare names (`Player`, `Network`, `Botnet`, `VirtualFileSystem`, `PlayerSkills`) |
| `ServerId` | Immutable identity of a server | Identity types are `<Entity>Id` strong types in live state; **exception (D-4): facts/payloads carry raw `Guid`** as the authored-content contract |
| `<Concept>` (static data) | Immutable runtime representation of one authored definition, already mapped into Domain terms | **No `Definition` suffix in Domain** (decision D-1): `*Definition` is reserved for Content authored schemas and Core port DTOs. Phase-2 renames: `CourseDefinition`→`Course`, `FacilityDefinition`→`Facility`, `JobRankDefinition`→`JobRank`, `CareerDefinition`→`Career`, `CompanyDefinition`→`Company`, `CrimeDefinition`→`Crime`, `FactionDefinition`→`Faction`, `AugmentationDefinition`→`Augmentation` |
| `<Concept>Catalog` | Immutable, validated collection of the static-data types with lookup (`ActivityCatalog.Empty`, `TryGet`, `Get`) | Suffix for the collection; members are the bare concept types |
| `BalanceConfig` | The one global static tuning record | Consistent with D-1; no rename |
| `<Concept>Formulas` | Pure derived-value calculations over `BalanceConfig` and state (`SkillFormulas`, `BotnetFormulas`…) | `Formulas` = calculations only; no state mutation, no I/O |
| `ServerActionMechanics` + `<Action>Outcome` | A state-transition operation and its immutable result | `Outcome` = result of one mechanics call, still inside Domain. Distinct from `Fact` (what happened, for consequences) and from Core `Event` (published occurrence) |
| `<ThingHappened>Fact` : `IGameFact` | Typed, transient occurrence handed to consequence processing | Past-tense verb phrase + `Fact`. String ID via `GameFactIds` (`"<area>.<kebab>"`, areas: `player.`, `server.`, `network.`, `cloud.`, `filesystem.`, `botnet.`, `activity.`, `script.` per D-9) is frozen once content references it |
| `<Concept>Kind` | Classification enum (`SkillKind`, `ActivityKind`…; post-D-8 also `AugmentationEffectKind` for effect keys) | `Kind` for “what sort of thing it is” |
| `<Concept>Mode` / `<Concept>Lifecycle` | Behaviour mode (`ActivityMode`), lifecycle phase (`ActivityLifecycle`, `ProgressionMode`) | `Mode` = ongoing behaviour choice; `Lifecycle` = position in a life cycle |
| `Game…` prefix | Whole-game scope (`GameState`, `GameSimulation`, `GameFactIds`) | `Game` prefix marks types whose scope is the whole run, as opposed to one subsystem |
| `<Project>AssemblyMarker` | Stable assembly reference for architecture tests | Lives in namespace `NullByte.<Project>` (D-5 fixes Domain's marker, currently in `NullByte.Core`) |
| Transitional vocabulary | `ProgramIds`, `Player.OwnedProgramIds` | M7 placeholders for the M8 capability system (D-10, rule 4); the capability system has since landed (M8.2) but these remain live for program→port mapping and persistence; phase 2 must not entrench them |

### 3.3 Overlaps and decisions

- **D-1 — `*Definition` means three different things in three layers.**
  Domain `CourseDefinition`/`FactionDefinition`/`BalanceConfig`… are runtime
  representations; Content has `*Definition` and `*ContentDefinition`
  authored-schema types (`BalanceConfigContentDefinition`); Core has DTOs
  such as `BalanceConfigDefinition`. The same balance concept is currently
  `BalanceConfigContentDefinition` (Content) → `BalanceConfigDefinition`
  (Core) → `BalanceConfig` (Domain).
  **Decision (checkpoint 1): drop `Definition` in Domain.** `*Definition`
  is reserved for Content authored schemas (`*ContentDefinition`) and Core
  port DTOs (`*Definition`); Domain runtime static data uses the bare
  concept name (see glossary). Renames are phase 2, Domain batch. The Core
  checkpoint (§6) must confirm the Core side of the pipeline
  (`<Concept>Definition` DTOs vs a future `*Dto` pattern) and the
  Content checkpoint (§4) the Content side.
  Affects §4 (Content), §6 (Core), §8 (Infrastructure providers).
- **D-2 — state holders without the `State` suffix.** `Employment`
  (company reputation/jobs), `PlayerSkills`, `Botnet`, `Network` and
  `VirtualFileSystem` are all mutable state holders owned by `GameState`,
  but only some carry the suffix.
  **Decision (checkpoint 1):** entity-like aggregates keep bare names
  (`Network`, `Botnet`, `VirtualFileSystem`, `Player`, `PlayerSkills` —
  the player's own skill collection is part of the player entity);
  identity-less holders carry `*State`. `Employment` is an identity-less
  holder (per-company dictionaries keyed by string), so it is renamed
  **`Employment` → `EmploymentState`** in phase 2. Type names are not
  serialized, so this does not touch the save format.
- **D-3 — `GameProgressionState` vs `*State` siblings, and file naming.**
  `ProgressionState.cs` contains `FactionState` + `AugmentationState`;
  `GameProgressionState.cs` contains `GameProgressionState` +
  `ProgressionMode`. `Game…` prefix is used here for “whole-run progression”
  while siblings are unprefixed. **Decision (checkpoint 1): keep the type
  name** (the Tutorial/Freeplay run scope genuinely is whole-run); the
  file-name mismatch is a phase-2 file-organisation item (rule 6), not a
  rename.
- **D-4 — facts carry raw `Guid`, not `ServerId`.** All `*Fact` records
  expose `Guid ServerId`; live state uses the `ServerId` strong type.
  **Decision (checkpoint 1): keep `Guid` in facts.** Facts are the
  authored-content boundary (`GameFactIds`, payload schemas), where the
  primitive is the stable contract. Recorded as an explicit exception to
  the `<Entity>Id` strong-type rule: strong types inside live state,
  primitives in facts/payloads.
- **D-5 — `DomainAssemblyMarker` is in namespace `NullByte.Core`.**
  The type exists only as a stable assembly reference for architecture
  tests, but its namespace contradicts its project. **Decision
  (checkpoint 1): rename namespace to `NullByte.Domain` in phase 2**
  (verify `Architecture.Tests` references first); type name is fine.
- **D-6 — multi-type files.** `ActivityDefinitions.cs` (289 lines) holds
  definitions, catalog, `ActivityState`, `Employment` and `Activity`;
  `ProgressionDefinitions.cs` and `ProgressionState.cs` mix definitions,
  catalogs, enums and state. **Decision (checkpoint 1):** vocabulary
  consequence only — file names must not claim “Definitions” for files
  whose main content is state. File splits are phase-2 organisation
  (rule 6), not renames.
- **D-7 — outcome vs fact naming for the same happening.**
  `ServerHackOutcome.Succeeded` (mechanics result) and `HackCompletedFact`
  (consequence input) describe one event from two sides. **Decision
  (checkpoint 1): keep both**; the glossary above fixes the distinction
  (`Outcome` = returned to the caller of mechanics, `Fact` = staged for
  consequences). No rename.
- **D-8 — `AugmentationModifier` enum is used as effect keys.**
  Members are targets (`HackingChance`, `BotnetCost`…), values are
  multipliers. Name suggests the modifiers themselves.
  **Decision (checkpoint 1): rename to `AugmentationEffectKind`** in
  phase 2, aligned with the `*Kind` classification-enum pattern. Phase 2
  must first check whether enum member names are serialized anywhere
  (save/content); if they are, the rename needs a migration or is dropped
  to a glossary-only note.
- **D-9 — fact ID string prefixes.** `GameFactIds` strings are
  `player.…`, `server.…`, `network.…`, `cloud.…`, `filesystem.…`,
  `botnet.…`, `activity.…`, `script.…` (2026-12-15 update: `player.…`
  added for `player.status-used`/`StatusInspectedFact`, the 14th fact —
  the original audit counted 13 facts and seven areas).
  **Decision (checkpoint 1): frozen** per cross-cutting rule 3; recorded
  here so §4 (Content conditions) reuses the same area prefixes.
- **D-10 — transitional vocabulary.** `ProgramIds` and
  `Player.OwnedProgramIds` are M7 placeholders for the M8 capability
  system (`ARCHITECTURE.md`). **Decision (checkpoint 1):** recorded as
  transitional; phase 2 must not entrench them. **(2026-12-15 update:)**
  the M8 capability system has landed (M8.2, §6 K-8), but `ProgramIds`
  is still used on `master` to map purchased programs to server ports
  (`ProgramCatalog`) and `OwnedProgramIds` is still the persisted
  ownership set — so the vocabulary remains transitional in a narrower
  sense (ownership/port mapping), not as an unlock mechanism.

## 4. NullByte.Content

Content owns authored definitions (JSON under `Content/`), their typed
schema types and validation. It has no runtime state and no dependency on
Core or Domain. Authored JSON is shipped data: key names are vocabulary too,
but unlike save keys they can be migrated with the content files themselves.

### 4.1 Inventory (45 .cs files, `Content/*.json` ×11 incl. manifest)

Folders: `Activities`, `Balance`, `Conditions`, `Facts`, `Narrative`,
`Network`, `Progression`. One `*ContentValidator` per area, one
`*ValidationError` record per area, `ContentAssemblyMarker` (namespace
correctly `NullByte.Content` — contrast D-5).

Two type-name patterns coexist:

| Pattern | Areas | Shape |
|---|---|---|
| (a) Envelope + items | `Narrative`, `Progression` (systems/capabilities/milestones/programs), `Conditions`, `Facts` | File root is `<Concept>ContentDefinition` (`NarrativeEventContentDefinition`, `ProgressionContentDefinition`); item types are bare `<Concept>Definition` (`NarrativeEventDefinition`, `CapabilityDefinition`, `DiscoveryDefinition`, `DialogueEntryDefinition`…); `ConditionDefinition` is an embedded polymorphic hierarchy with no envelope |
| (b) Everything `*ContentDefinition` | `Activities`, `Network`, `Balance`, faction/augmentation catalogues | Root and items all carry the suffix (`ActivityCatalogContentDefinition` → `ActivityCourseContentDefinition`…; `NetworkContentDefinition` → `ServerContentDefinition`; `FactionCatalogContentDefinition` → `FactionContentDefinition`) |

Exceptions: `BalanceConfigContentDefinition` is a
`Dictionary<string,double>` subclass, not a record — its keys are Core
`BalanceConfigDefinition` property names, coupling the JSON vocabulary to
Core member names. `ProgressionCatalogContentDefinition.cs` mixes the
faction and augmentation catalogues (pattern b) in one file, while
`ProgressionContentDefinition` (pattern a) sits beside it.

Validation errors: `Network`, `Progression`, `Narrative` and `Conditions`
use `(Code, Path, Message)` records in their own files; `Balance`
(`BalanceContentValidationError`) and `Activities`
(`ActivityContentValidationError`) use `(Path, Message)` and live inside
the validator file.

JSON identity keys differ by file: `id` (progression, dotted slugs such as
`tool.network-map`), `name` as lowercase slug (activities, factions),
`hostname` (network servers, also the player-facing identity).

(2026-12-15 update: `Content/progression.json` gained capability
definitions (`network.inspect`, `botnet.*`, `cloud.*`, `activities.*`,
`factions.*`, `augmentations.*`, `prestige.install`, `system.dialog`),
new milestone grants, and the `tutorial.expansion.first-backdoor`
milestone — authored-data changes only; no schema or key changes, so
C-3 stands.)

### 4.2 Glossary (settled)

| Term / pattern | Meaning in Content | Naming rule |
|---|---|---|
| `<Concept>ContentDefinition` | The file-root (envelope) type of an authored content file, holding the item lists | Per decision C-1 (pattern a): roots only — items are `<Concept>Definition` |
| `<Concept>Definition` | One authored item inside a content file, or an embedded authored construct (`ConditionDefinition`, `FactPayloadFilterDefinition`) | Per decision C-1. **Exception (C-4):** `BalanceConfigContentDefinition` keeps the `Content` infix — it is a `Dictionary<string,double>` whose keys are Core property names |
| `<Area>ContentValidator` | Validates one area's authored definitions, returns its error records | `Validator` = validation only, no loading/mapping (loading is Infrastructure, §8) |
| `<Area>ContentValidationError` | One validation finding | Unified shape per decision C-2: `(Code, Path, Message)` |
| `<Condition>ConditionDefinition` | One node of the authored condition tree, discriminated by JSON `type` (`allOf`, `capabilityAvailable`…) | Type-discriminator strings are frozen content vocabulary (rule 3) |
| `Content…` prefix/suffix | Marks “authored, not runtime” | The Domain checkpoint (D-1) reserved bare names for Domain runtime types and `*Definition` for Content/Core; C-1 settles which Content types carry `Content` |
| JSON identity keys | Per-file identity field: `id` (progression), `name` slug (activities, factions), `hostname` (network) | Frozen as-is per C-3; unification would be a content-format migration |

### 4.3 Overlaps and decisions

- **C-1 — two `*Definition` patterns inside one project.** Pattern (a)
  envelope/item and pattern (b) all-`ContentDefinition` mean the same
  suffix pair (`NarrativeEventDefinition` vs `FactionContentDefinition`)
  signifies different things by area.
  **Decision (checkpoint 2): pattern (a) everywhere.** Roots keep
  `*ContentDefinition`; items become bare `*Definition`
  (`ServerContentDefinition`→`ServerDefinition`,
  `ActivityCourseContentDefinition`→`ActivityCourseDefinition`,
  `FactionContentDefinition`→`FactionDefinition`,
  `BalanceConfigContentDefinition`→`BalanceConfigDefinition` is *not*
  covered — see C-4: the balance root stays as-is or is renamed at the
  Core checkpoint, since its keys are Core property names).
  Content items remain authored schemas and Domain items runtime types;
  project/namespace carries that distinction, not the suffix.
  Affects §6/§8 mapping code names.
- **C-2 — validation-error shape and placement.** Two shapes
  (`Code` present/absent), two placements (own file vs inside validator).
  **Decision (checkpoint 2): unify shape and placement.**
  `<Area>ContentValidationError(Code, Path, Message)`, one record per
  area in its own file; `BalanceContentValidationError` and
  `ActivityContentValidationError` gain `Code` and move to own files
  (named `BalanceContentValidationError.cs` /
  `ActivityContentValidationError.cs`). `ConditionValidationError`
  keeps its name (shared embedded-construct error, not area content).
  Low risk: consumed by Infrastructure and tests.
- **C-3 — JSON identity key is `id`, `name`, or `hostname` by file.**
  **Decision (checkpoint 2): freeze as-is.** Recorded as content
  vocabulary. Unification would be a content-format migration (saved
  games store resolved IDs), not a rename; revisit only if a format
  version bump happens for other reasons. C# property names stay as-is.
- **C-4 — `BalanceConfigContentDefinition` keys are Core property names.**
  The dictionary couples authored JSON keys to Core DTO member names.
  **Decision (checkpoint 2):** record as a known coupling; any Core-side
  rename of `BalanceConfigDefinition` properties (§6) must treat the JSON
  keys as content vocabulary (rule 3), not free renames. The type keeps
  its name (§10.2).
- **C-5 — “Catalog” in Content names.** `ActivityCatalogContentDefinition`
  and `FactionCatalogContentDefinition` are file roots holding lists;
  `ProgressionCatalogContentDefinition.cs` is a *file* holding two
  unrelated catalogues and not named after either type. **Decision
  (checkpoint 2):** no type renames beyond C-1; file organisation is
  phase 2 (cf. D-6, rule 6).

## 5. NullByte.ScriptApi

The player-facing contract: everything a player script can name. Names here
are gameplay language, documented for players, and renaming them breaks
player scripts (allowed by the phase-1 constraint, but the most visible
breakage in the programme). One flat namespace, `NullByte.ScriptApi`; the
`Script` prefix on every public type is the marker.

### 5.1 Inventory (13 files)

| Group | Types/members |
|---|---|
| Root contract | `IScriptApi` (the `nb` object): sub-API properties `Player`, `Files`, `Botnet`, `Cloud`, `Activities`, `Factions`, `Augmentations`, `Storage`; actions `HackAsync`…`OpenPortAsync`, `ScanAsync`, `GetServer*Async` inspectors, process control `RunAsync`/`ExecAsync`/`PsAsync`/`Kill`/`KillAll`/`ScriptRunningAsync`/`GetScriptRamAsync`; `Print`, `SleepAsync` |
| Sub-API contracts | `IScriptPlayerApi`, `IScriptFilesApi`, `IScriptBotnetApi`, `IScriptCloudApi`, `IScriptActivitiesApi`, `IScriptFactionsApi`, `IScriptAugmentationsApi` |
| Throwing action results | `ScriptHackResult`, `ScriptGrowResult`, `ScriptWeakenResult`, `ScriptBackdoorResult`, `ScriptNukeResult`, `ScriptOpenPortResult` — rejections throw `ScriptApiException` instead. Five of the six name the server `TargetHostname` (all but OpenPort; see S-4) |
| Bool-style action results | `ScriptBotnetPurchaseResult`, `ScriptCloudActionResult`, `ScriptActivityActionResult` — `(Succeeded, …, Code)` with the failure text in `FailureMessage` (Botnet/Cloud) or `Message` (Activities) |
| Other outcome | `ScriptCrimeOutcome` — aggregated start+poll result (`Started`, `Completed`, `Succeeded`, `Chance`, …) |
| Information DTOs | `ScriptFactionInfo`, `ScriptAugmentationInfo`, `ScriptBotnetNodeInfo`, `ScriptCloudServerInfo`, `ScriptJobInfo`, `ScriptSkillInfo`/`ScriptSkillsInfo`, `ScriptProcessInfo` (+ `ScriptProcessState` enum) |
| Live-state DTOs | `ScriptActivityStatus`, `ScriptPortStatus` |
| Infrastructure of the contract | `ScriptApiException` (`Code` kebab-case), `RamCostAttribute` (no `Script` prefix), `ScriptApiAssemblyMarker` |

Member-naming facts: `Async` suffix on every awaitable member (sync
exceptions are genuinely synchronous: `Print`, `Kill`, `KillAll`,
`Player.Money`, `Storage`); `Get…Async` for inspectors, but `ListAsync`
(Files), `NumberOfNodesAsync` (Botnet), `WorkAsync`/`StudyAsync`/
`TrainAsync`/`CrimeAsync` (area-named activity starters); result records
name the server `TargetHostname` (Hack/Grow/Weaken/Backdoor/Nuke) but
`Hostname` (OpenPort, ProcessInfo); `GetSkillLevelAsync` lives on
Activities, not Player (documented on `IScriptPlayerApi`).

(2026-12-15 update: no public ScriptApi names changed on `master` since
the audit. Capability enforcement (M8.2) lives in the Scripting
adapters (§7), not here — the only ScriptApi-visible change is
documented semantics: `ScriptCloudServerInfo.UsedRam` is 0 when the
caller lacks `scripts.inspect`. The Factions and Augmentations
contracts both live in `ScriptProgressionApi.cs` — a rule-6
file-name-mismatch split candidate.)

### 5.2 Glossary (settled)

| Term / pattern | Meaning in ScriptApi | Naming rule |
|---|---|---|
| `Script…` prefix | “Visible to / named from player scripts” | Every public type carries it except `RamCostAttribute` (compiler-facing metadata, S-1) |
| `IScript<Area>Api` | A sub-object of `nb` (`nb.Botnet`) | `I` + `Script` + area + `Api`; the property on `IScriptApi` drops the prefix (`Botnet`) |
| `Script<Action>Result` | Result of a server action; rejection throws | Throwing family |
| `Script<Area>ActionResult` | Result of a bool-style sub-API action; failure is in the result: `Succeeded`/`Code`/`Message` properties (`Code` trailing with a default today) | Unified bool-style family (S-2): `ScriptBotnetPurchaseResult`→`ScriptBotnetActionResult`, `FailureMessage`→`Message` |
| `ScriptCrimeOutcome` | Aggregated crime result (start + poll until done) | Keeps `Outcome` (S-2) — not one action's result, so outside the `*Result` families |
| `Hostname` (result records) | The server a result/action targeted | Unified name (S-4): `TargetHostname`→`Hostname` on Hack/Grow/Weaken/Backdoor/Nuke results |
| `Script<Concept>Info` | Descriptive snapshot DTO returned by getters | `Info` = description |
| `Script<Concept>Status` | Live/dynamic state DTO | `Status` = current live state (S-3) |
| `*Async` | Awaits game time / the mailbox | No `Async` = completes synchronously from snapshot or process table |
| `pid` / `Process` | A launched script run | Unix-derived process vocabulary, shared with §7 Scripting |

### 5.3 Overlaps and decisions

- **S-1 — `Script` prefix redundancy.** Inside `NullByte.ScriptApi` the
  prefix repeats the namespace; but type names surface in player scripts,
  diagnostics and docs, where the namespace is invisible.
  **Decision (checkpoint 3): keep the prefix.** `RamCostAttribute` is the
  recorded exception (attribute suffix is the marker, and the compiler
  reads it).
- **S-2 — three result families, two failure-text names.**
  Throwing `Script<Action>Result`; bool-style
  `Script<Area>ActionResult`/`…PurchaseResult` with `FailureMessage`
  (Botnet/Cloud) vs `Message` (Activities); `ScriptCrimeOutcome` outside
  both families. The throwing/bool-style split itself is documented API
  semantics (`IScriptApi` remarks) and stays.
  **Decision (checkpoint 3): unify the bool-style family.** One pattern,
  `Script<Area>ActionResult` (Botnet's `ScriptBotnetPurchaseResult` is
  renamed into it), properties `Succeeded`/`Code`/`Message` everywhere,
  `FailureMessage`→`Message`. `ScriptCrimeOutcome` keeps `Outcome`
  because it is an aggregated poll-until-done result, not one action's
  result. The throwing server-action family is unchanged.
- **S-3 — `Status` vs `Info`.** `ScriptActivityStatus` (live activity
  state) and `ScriptPortStatus` (live per-port state) vs `*Info`
  descriptive DTOs.
  **Decision (checkpoint 3): keep both words** with the §5.2 meanings —
  `Status` = live state that changes while you watch, `Info` =
  description snapshot. No renames.
- **S-4 — misplaced/mixed member names.** `GetSkillLevelAsync` on
  Activities; `NumberOfNodesAsync`, `ListAsync` vs `Get…Async`;
  `TargetHostname` vs `Hostname` in results.
  **Decision (checkpoint 3):** `GetSkillLevelAsync` stays on Activities
  as a documented wart (moving it breaks scripts for no semantic gain);
  `TargetHostname`→`Hostname` in the Hack/Grow/Weaken result records in
  phase 2 (player-visible but mechanical).
  **(2026-12-15 update:)** `ScriptBackdoorResult` and `ScriptNukeResult`
  also carry `TargetHostname` on current `master` — the original audit
  missed them. The phase-2 rename covers all five records.
- **S-5 — `Process` vocabulary.** `ScriptProcessInfo`, `pid`,
  `Run/Exec/Ps/Kill/KillAll` mirror terminal `run/exec/ps/kill`. Settled
  here as the shared ScriptApi/Scripting/Core-terminal term (§6, §7 must
  reuse it, not introduce `Job`/`Task` synonyms).

## 6. NullByte.Core

Core owns orchestration: the game-owner runtime (`GameRuntime/`), typed
commands and queries, the terminal framework (`Terminal/`), gameplay use
cases (`Gameplay/`, `Files/`), persistence contracts (`Persistence/`),
conditions/facts plumbing (`Conditions/`, `Facts/`), narrative ports
(`Narrative/`), script-launcher ports (`Scripting/`) and application
lifetime (`Lifecycle/`). 212 `.cs` files on `master` (2026-12-15) —
the largest overlap surface.

### 6.1 Inventory by subsystem

| Subsystem | Vocabulary found |
|---|---|
| Runtime (`GameRuntime/Game`, `IGame`) | Owner-thread runtime; `IGame.SubmitAsync(ICommand<T>)`, `IGameQueries.QueryAsync(IGameQuery<T>)` sharing one FIFO mailbox; `GameDynamicView Current/Views`, `GameEvent Events`, `GameClock Clock` |
| Commands (`GameRuntime/Commands`) | `ICommand`, `ICommand<TResult>`, `ICommandHandler<,>`, `CommandContext` (staging: events/facts/operations/cancellations), `CommandResult<T>` (`CommandResultStatus`, `CommandResultCodes`), `Actor`/`ActorKind`, `IActorPolicy` (+`AllowAll…`, `ScriptRestricted…`, and — 2026-12-15 update — `CapabilityActorPolicy`, composed by `GameFactory` as `CapabilityActorPolicy(ScriptRestrictedActorPolicy, CapabilityAvailability)`; it maps typed commands to authored capability IDs, fails closed when a mapped capability is undefined, and exempts `ActorKind.System`), `CommandHandlerRegistry`; internals `QueuedCommand`, `PendingCommandTracker` |
| Queries (`GameRuntime/Queries`) | `IGameQuery<TResult>`, `IGameQueryHandler<,>`, `GameQueryHandlerRegistry`, 16 `Get<Concept>Query` records (2026-12-15 update: +`GetJournalGuideQuery`); results are `*View` DTOs (`PlayerProfileView`, `NetworkOverviewView`, `BotnetStateView`, `ActivityConfigurationView`…) in `GameQueryViews.cs` and per-area files, except `GetJournalGuideQuery` → `ImmutableArray<JournalGuideEntry>` (entry + handler in the query's own file; see K-2 update) |
| Views (`GameRuntime/Views`) | `GameDynamicView` (+ nested `ActivityProgressView`, `GameOperationView`) — the pushed snapshot; `GameDynamicViewFactory`, `GameDynamicViewStream` |
| Events (`GameRuntime/Events`) | `GameEvent` base (sequence) + `FileChangedEvent`, `MilestoneCompletedEvent`, `PlayerLocationChangedEvent`, `WorkingDirectoryChangedEvent`; `HackCompletedEvent` and `ActivityConfigurationChangedEvent` live in `Gameplay/` instead |
| Operations/Time/Simulation | `ITimedOperation`, `OperationRegistry`, `OperationContext`; `GameClock`, `GameClockState`, `GameClockRestoreState`; `GameTickContext`, `IFactsProcessor`/`ProgressionFactsProcessor`, `TickBuffer` |
| Sessions | `IGameSession`/`GameSession` — owner of the active `IGame`+`IGameQueries` pair |
| Gameplay/Files | `<Action>Command` + `<Action>CommandHandler` pairs (some grouped: `ActivityCommands.cs`, `CloudServerCommands.cs`, `FactionCommands.cs` hold several each); result payloads `HackResult`…`CloudServerResult`, `ProgramPurchaseResult`; `GameFactory`/`IGameFactory` (2026-12-15 update: `IGameFactory.CreateNewGame(ProgressionMode)` overload; journal-guide handler registered), `ServerTargetResolver`, `*CatalogMapper` (2 files); `CapabilityAvailability` gained `Milestones` (catalog-order projection) and `IsDefined(capabilityId)` |
| Content ports (DTOs) | `IActivityCatalogProvider`→`ActivityCatalogDefinition` (+`ActivityCourseDefinition`…), `IBalanceConfigProvider`→`BalanceConfigDefinition`, `IInitialNetworkProvider`→`InitialNetworkDefinition`, `IProgramCatalogProvider`→`ProgramCatalog`, `IProgressionCatalogProvider`→`ProgressionCatalog` (members `*Entry`: `FactionCatalogEntry`…), `INarrativeCatalogProvider`→`NarrativeCatalog` |
| Persistence | `IGameSaveCoordinator`/`GameSaveCoordinator` (2026-12-15 update: `StartNewGameAsync(NewGameMode, …)` replaces the parameterless form; prestige preserves the active progression mode), `IGameSaveSlotStore`, `IGameSaveMigration`, `IGameContentIdentityProvider`, `NewGameMode` enum (Core contract, mapped to Domain `ProgressionMode` by the coordinator); model `GameSaveSnapshot` (+ nested `GameSave*Snapshot` records), `GameSaveSlotInfo`, `GameContentIdentity`; capture `IGameSaveSnapshotSource`/`GameSaveSnapshotFactory`; restoration `GameSaveRestorer` (now also takes optional `IProgramCatalogProvider`/`IProgressionCatalogProvider` and validates purchased programs, completed milestones, faction/augmentation references and pending narrative deliveries against the active catalogs), `RestoredGameState` |
| Scripting ports | `IScriptLauncher`, `IScriptProcessPersistence`, `PersistedScriptValue` |
| Terminal | `ICommand` (**second** `ICommand` — non-generic, `Descriptor`+`Execute`), `CommandContext` (**second**), `ICommandDispatcher`, `ICommandCompleter`, `CommandRegistry`/`CommandRegistryFactory`, `CommandDescriptor`/`CommandArgumentDescriptor`, `CommandSuggestion`, `CompletionService`/`CompletionContext`/`CompletionResult`, parsers, `ITerminalSession`/`TerminalSession` (2026-12-15 update: `ITerminalSession.AcknowledgeNarrativeDeliveryAsync(deliveryId)` — acknowledgement is deferred until Presentation projects the entry; `TerminalOutputEntry` gained the optional `NarrativeDeliveryId`), `TerminalResult`, `TerminalOutputEntry`, `TerminalOperationProgress` |

### 6.2 Glossary (settled)

| Term / pattern | Meaning in Core | Naming rule |
|---|---|---|
| `ICommand<TResult>` / `ICommandHandler<,>` | Typed state-changing request + its synchronous owner-thread handler (`GameRuntime/Commands`) | The fundamental pipeline contract; keeps the bare name (K-1) |
| `IGameQuery<TResult>` / `IGameQueryHandler<,>` | Typed read-only request + handler | `Query` reserved for the mailbox read path; `Get<Concept>Query` for concrete queries |
| `CommandContext` (GameRuntime) | Per-command staging context (actor, events, facts, operations, cancellations) | Keeps the bare name (K-1) |
| `Routine` family (Terminal) | A registered terminal routine the dispatcher executes from tokenised input (`IRoutine`, `RoutineContext`, `IRoutineDispatcher`, `IRoutineCompleter`, `RoutineDescriptor`, `RoutineRegistry`…) | `Routine` = terminal-side execution unit, distinct from pipeline `Command` (K-1). Phase-2 renames from the current `Terminal.ICommand`/`CommandContext`/`CommandDescriptor`… set (see §6.1 inventory for today's names). Player-facing terminal words unchanged |
| `CommandResult<T>` | Envelope: Success/Rejected/Failure + payload | Distinct from per-command result *payloads* (K-5) |
| `<Action>Result` (payload) | The payload inside `CommandResult<T>` for one command (`HackResult`, `CloudServerResult`, `ProgramPurchaseResult`…) | Payload = `<Action>Result`; envelope = `CommandResult<T>` (K-5) |
| `GameDynamicView` | The continuously pushed immutable snapshot | Pushed counterpart of queried `*View` DTOs (K-2) |
| `<Concept>View` (query DTOs) | Immutable on-demand read DTO returned by a query handler | K-2. **Exception (2026-12-15 update):** `GetJournalGuideQuery` returns `ImmutableArray<JournalGuideEntry>` — `JournalGuideEntry` (with `UnlockedByMilestoneName`/`PathOrder`) is defined beside the query, not in `GameQueryViews.cs`, and carries no `View` suffix (K-2 update) |
| `GameEvent` / `<ThingHappened>Event` | Ordered, published occurrence (past tense) | `Event` = published to observers; Domain `Fact` = consequence input; outcomes = mechanics results (D-7) |
| `*Provider` (port) | Core-owned port supplying static authored data at composition (`IActivityCatalogProvider`) | `Provider` = supplies data, creates nothing live (K-4). Distinct from `GameFactory` (creates runtimes) |
| `*Definition` (Core DTO) | Port DTO crossing from Infrastructure (`ActivityCourseDefinition`, `BalanceConfigDefinition`) | The one Core DTO suffix (K-3), including the former `*Entry` progression DTOs (`FactionCatalogEntry`→`FactionDefinition`…) in phase 2 |
| `*Coordinator` | Orchestrates one multi-step use case across ports (`GameSaveCoordinator`: capture → store → restore → session replacement) | `Coordinator` = sequencing owner, holds no game state itself |
| `*Registry` | Owns a registration table and resolves by key (`CommandHandlerRegistry`, `GameQueryHandlerRegistry`, `OperationRegistry`, Terminal `RoutineRegistry`) | `Registry` = register-once/resolve-many table; sealed after composition |
| `*Factory` | Creates one kind of object graph (`GameFactory` builds a runtime; `GameSaveSnapshotFactory`/`GameDynamicViewFactory` build projections) | `Factory` = creates, `Provider` = supplies data (K-4) |
| `*Model` | — | **Not used** in Core (or anywhere): read shapes are `*View`/`*Definition`/`*Snapshot`, wire shapes are Infrastructure `*Dto`. Do not introduce `Model` types |
| `Game…` prefix | Whole-runtime scope (`GameFactory`, `GameSession`, `GameClock`, `GameSaveSnapshot`…) | Consistent with Domain §3.2 |
| `NewGameMode` (Core) vs `ProgressionMode` (Domain) | Application-facing new-game choice (`Persistence/Contracts/NewGameMode`, used by `IGameSaveCoordinator.StartNewGameAsync` and Presentation's dialog) vs the Domain run-state enum it maps to | Member names deliberately parallel (`Tutorial`/`Freeplay`); the Core type exists so Presentation/coordinator code need not depend on Domain vocabulary (2026-12-15 update, K-8) |
| `CapabilityActorPolicy` | Decorator `IActorPolicy` mapping typed commands to authored capability IDs and checking `CapabilityAvailability`; composed outside `ScriptRestrictedActorPolicy` by `GameFactory` | `*ActorPolicy` = authorization evaluated before the handler; composition order is capability (outer) → script deny-list (inner); `System` actors exempt (2026-12-15 update, K-8, DECISIONS ##51) |
| `Session` | Long-lived owner replaced as a unit (`IGameSession`, `TerminalSession`) | K-6 |
| `Queued*` / `Pending*` | Internal mailbox plumbing | Internal only; never public vocabulary |

### 6.3 Overlaps and decisions

- **K-1 — two `ICommand`, two `CommandContext` in one project.**
  `NullByte.Core.GameRuntime.Commands.ICommand<TResult>` (pipeline) vs
  `NullByte.Core.Terminal.ICommand` (terminal `Execute` with descriptor);
  likewise both `CommandContext`s. Namespaces disambiguate for the
  compiler, not for readers, docs, or `using` lists.
  **Decision (checkpoint 4): the pipeline keeps `ICommand`/`CommandContext`;
  the Terminal types move to a `Routine` vocabulary** — a terminal
  “command” is a routine the dispatcher runs, not a pipeline command.
  Phase-2 renames (Terminal namespace):
  `ICommand` → `IRoutine`,
  `CommandContext` → `RoutineContext`,
  `ICommandDispatcher` → `IRoutineDispatcher`,
  `ICommandCompleter` → `IRoutineCompleter`,
  `CommandDescriptor` → `RoutineDescriptor`,
  `CommandArgumentDescriptor` → `RoutineArgumentDescriptor`,
  `CommandRegistry` → `RoutineRegistry`,
  `CommandRegistryFactory` → `RoutineRegistryFactory`.
  Types describing input/output rather than the routine itself keep their
  names (`CommandLineParser`, `CompletionService`, `TerminalResult`,
  `TerminalSession`, `TerminalOutputEntry`, built-in routine classes in
  `Terminal/Commands/`). Player-facing terminal *words* (`hack`, `ls`…)
  are unchanged — this is code vocabulary only. No existing “routine”
  usage collides.
- **K-2 — `*View` has three meanings.** (i) `GameDynamicView` pushed
  snapshots; (ii) query-result DTOs (`PlayerProfileView`…); (iii)
  Presentation §9 WPF `*View` controls. (i) and (ii) coexist in Core.
  **Decision (checkpoint 4): keep all three** with the §6.2 meanings —
  Core `*View` = immutable read model (pushed `GameDynamicView…` vs
  queried `<Concept>View`), Presentation `*View` = XAML element,
  distinguished by project/namespace. No renames.
  **(2026-12-15 update:)** `GetJournalGuideQuery` returns
  `ImmutableArray<JournalGuideEntry>` — an `*Entry`-suffixed Core DTO,
  which K-3 rejected for catalog DTOs. Kept deliberately: the result is
  a list of guide entries (not a view of one concept), the type was
  introduced with M8.5 after this audit, and renaming it for suffix
  purity alone is not worth the churn. Recorded as an explicit
  exception; new query DTOs should still default to `*View`.
- **K-3 — Core DTO suffixes: `*Definition` vs `*Entry` vs bare.**
  After C-1, Content items and Core DTOs share identical type names in
  different namespaces (`Content.Activities.ActivityCourseDefinition` /
  `Core.Gameplay.ActivityCourseDefinition`) — acceptable and arguably
  desirable for mapping code. But the progression DTOs use
  `FactionCatalogEntry`/`AugmentationCatalogEntry` and bare
  `ProgressionCatalog`/`ProgramCatalog` for the roots.
  **Decision (checkpoint 4): `*Definition` is the one Core DTO suffix.**
  `*Entry` → `*Definition` (`FactionCatalogEntry`→`FactionDefinition`
  Core-side — Domain's post-D-1 bare `Faction` avoids collision);
  identical Content/Core DTO names kept deliberately, namespaces
  distinguish layers. (C-4: balance JSON keys are
  `BalanceConfigDefinition` property names — any rename there is a
  content-format change.)
- **K-4 — `Provider`/`Factory`/`Catalog`/`Mapper` for the content
  pipeline.** One concept (activity catalogue) currently appears as
  Domain `ActivityCatalog`, Core `ActivityCatalogDefinition` +
  `IActivityCatalogProvider`, Content `ActivityCatalogContentDefinition`.
  `GameFactory` creates runtimes; `*CatalogMapper` (only faction/
  augmentation) maps DTO→Domain catalog, other mappings live in
  `GameFactory`.
  **Decision (checkpoint 4): keep `*Provider` ports** and the §6.2
  meanings; the full pipeline naming is recorded in §8.2. Mapper
  consolidation is organisation, not vocabulary — note only.
- **K-5 — result payloads vs envelope.** `CommandResult<T>` wraps
  payloads named `HackResult`, `CloudServerResult`,
  `ProgramPurchaseResult`… **Decision (checkpoint 4): keep**; glossary
  records payload = `<Action>Result`, envelope = `CommandResult<T>`. No
  rename.
- **K-6 — `Session`.** `GameSession` (active runtime owner) vs
  `TerminalSession` (transcript/prompt owner) vs Presentation/editor
  session concepts (§9). **Decision (checkpoint 4): keep**; `Session` =
  long-lived owner that is replaced as a unit (both fit). No rename.
- **K-7 — event types outside `Events/`.** `HackCompletedEvent`,
  `ActivityConfigurationChangedEvent` in `Gameplay/`.
  **Decision (checkpoint 4):** phase-2 file organisation only (cf. D-6,
  rule 6); names are correct.
- **K-8 — capability enforcement vocabulary (2026-12-15 update).**
  M8.2 landed after the original audit: `CapabilityActorPolicy`
  (`GameRuntime/Commands`) wraps `ScriptRestrictedActorPolicy` in
  `GameFactory`, mapping each typed gameplay command to a stable
  capability ID (`server.operations`, `files.navigation`, …; rejection
  codes `capability-not-defined`/`capability-not-available`) and
  checking `CapabilityAvailability`; `System` actors are exempt and
  Freeplay grants everything. Related settled names from the same
  landing: Core `NewGameMode` (vs Domain `ProgressionMode`, §6.2),
  `ITerminalSession.AcknowledgeNarrativeDeliveryAsync` +
  `TerminalOutputEntry.NarrativeDeliveryId` (acknowledge-after-projection,
  M8.5), and `GetJournalGuideQuery`/`JournalGuideEntry` (K-2 update).
  ScriptApi-side enforcement is recorded at §7 R-5; Presentation-side
  at §9. **Decision:** names kept as-is (DECISIONS ##51–52); no phase-2
  renames proposed for these types.

## 7. NullByte.Scripting

Roslyn compilation, collectible loading, execution lifecycle, and the
adapters that implement ScriptApi (§5) over Core (§6). Almost everything is
`internal`; the public surface is `ScriptService`, `ScriptDiagnostic`
(+ `ScriptDiagnosticSeverity`) and `ScriptingAssemblyMarker`, so naming
here is maintainer-facing, not player-facing.

### 7.1 Inventory

| Group | Types |
|---|---|
| Adapters (`Adapters/`) | `ScriptApiAdapter` (core adapter over `IGame`/`IGameQueries`; 2026-12-15 update: also the ScriptApi capability gate — `HasCapability`/`RequireCapability` against the live capability projection, `QueryAsync(query, capabilityOverride)` with a query→capability map and fail-closed `query-not-authorized` for unmapped queries), `Script<Area>ApiAdapter` per sub-API (`ScriptPlayerApiAdapter`…; `ScriptActivitiesApiAdapter` passes per-area capability overrides, `ScriptPlayerApiAdapter.Money` requires `player.profile`) each implementing its `IScript<Area>Api`, `ScriptNameMatching`, `ScriptApiAdapterCloudExtensions` (one extension method, `UsedRamOrZero`; now returns 0 without `scripts.inspect`) |
| Compilation (`Compilation/`) | `ScriptCompiler` (+ `ScriptCompilation` result, `ScriptPath`), analyzers `ScriptSecurityAnalyzer`/`ScriptRamAnalyzer` (static), include pipeline `IncludeScanner`/`IncludeResolver`/`IncludeDirective`/`IncludeGraph`/`ResolvedSource` (**no `Script` prefix**), `RamCostComponent`, public `ScriptDiagnostic` |
| Runtime (`Runtime/`) | `ScriptService` (public; implements Core ports `IScriptLauncher` + `IScriptProcessPersistence`), `ScriptProcess` (one launched process: pid, host, storage, state), `ScriptProcessManager` (thread-safe process table + PID allocation), `ScriptRunner` (loads one compilation into a collectible context and runs it; nested `ScriptLoadContext`), `ScriptStorageDictionary` (`nb.Storage` implementation) |

### 7.2 Glossary (settled)

| Term / pattern | Meaning in Scripting | Naming rule |
|---|---|---|
| `Script…` prefix | Project-concept types (`ScriptCompiler`, `ScriptService`, adapters) | Types named for a Scripting concept carry it (R-1): include pipeline becomes `ScriptIncludeScanner`/`ScriptIncludeResolver`/`ScriptIncludeDirective`/`ScriptIncludeGraph`; generic helper records (`ResolvedSource`, `RamCostComponent`, `LoadedScript`) stay plain |
| `Process` | One launched script run (`ScriptProcess` live object; ScriptApi `ScriptProcessInfo` DTO; Core persistence launch records) | The one word across layers (R-4/S-5); suffix marks the representation |
| `<Area>ApiAdapter` | Implements one `IScript<Area>Api` over the shared `ScriptApiAdapter` | `Adapter` = translates ScriptApi ↔ Core pipeline; never owns processes |
| `ScriptProcessManager` | Thread-safe table of live `ScriptProcess`es; allocates PIDs | `Manager` = owns a mutable collection/table (R-2) |
| `ScriptRunner` | Executes one `ScriptCompilation` to completion in a collectible context | `Runner` = runs one unit of work, owns nothing long-lived (R-2) |
| `ScriptService` | Public facade: launching, RAM reservation, restart-from-save; implements the Core ports | `Service` = the project's public entry point (R-2) |
| `ScriptDiagnostic` | Structured compile/analysis finding with severity (public) | Shared with Presentation (§9) |
| `RequireCapability` / `HasCapability` (on `ScriptApiAdapter`) | Internal adapter-boundary authorization: throw `ScriptApiException("capability-not-available", …)` / test the live `AvailableCapabilityIds` projection | Capability checks for actor-neutral surfaces (queries, direct launcher calls) live here, not in Core (§6 K-8, R-5) |

### 7.3 Overlaps and decisions

- **R-1 — `Script` prefix is applied inconsistently.** Compilation types
  are `ScriptCompiler`/`ScriptRamAnalyzer`/`ScriptSecurityAnalyzer`/
  `ScriptPath`, but the include pipeline is `IncludeScanner`,
  `IncludeResolver`, `IncludeDirective`, `IncludeGraph` and the result
  record `ResolvedSource` — all internal, all in
  `NullByte.Scripting.Compilation`.
  **Decision (checkpoint 5): prefix the include types**
  (`ScriptIncludeScanner`, `ScriptIncludeResolver`,
  `ScriptIncludeDirective`, `ScriptIncludeGraph`); generic helper records
  (`ResolvedSource`, `RamCostComponent`, `LoadedScript`) keep plain names.
  Rule: types named for a Scripting concept carry the `Script` prefix.
- **R-2 — `Service`/`Manager`/`Runner` for the runtime trio.**
  `ScriptService` (facade + Core ports), `ScriptProcessManager` (table +
  PIDs), `ScriptRunner` (execute one compilation) are genuinely different
  roles, but nothing in the names tells a reader which is which; the same
  three suffixes are used loosely elsewhere (§8, §9 will need the same
  meanings).
  **Decision (checkpoint 5): keep the names, fix the meanings** in §7.2
  as project-wide suffix definitions: `Manager` owns a table, `Runner`
  executes one unit, `Service` is the public facade. No renames.
- **R-3 — `ScriptApiAdapterCloudExtensions`.** A static extension class
  (one method, `UsedRamOrZero`) named as if it were part of the adapter
  family. **Decision (checkpoint 5):** optional phase-2 rename to
  `ScriptCloudServerRamExtensions` or fold into `ScriptCloudApiAdapter`
  — organisation, minor (§10.5).
- **R-4 — process vocabulary alignment.** `ScriptProcess` (internal live
  object) vs ScriptApi `ScriptProcessInfo` (player DTO) vs Core
  `PersistedScriptValue`/launch records vs Terminal `ps`. **Decision
  (checkpoint 5):** consistent with S-5 — `Process` is the one word for a
  launched script run in every layer; the suffixes (`Info`,
  `Persisted…`, none) mark the representation. No renames.
- **R-5 — capability enforcement at the adapter boundary (2026-12-15
  update).** M8.2 (DECISIONS ##51): typed-command capability checks live
  in Core (`CapabilityActorPolicy`, §6 K-8), but `IGameQueries` and
  `IScriptLauncher` are actor-neutral, so ScriptApi read queries and
  direct process operations (`Run`/`Exec`/`Ps`/`Kill`/`KillAll`/…) are
  authorized in `ScriptApiAdapter` (`RequireCapability`, codes
  `capability-not-available` / `query-not-authorized`); unmapped query
  types fail closed. **Decision:** names kept; the adapter is the
  recorded authorization boundary for actor-neutral ScriptApi surfaces.
  No phase-2 renames proposed.

## 8. NullByte.Infrastructure

Persistence mechanics and content-loading adapters. Infrastructure
implements Core-owned ports; it owns the save *format* (currently v12,
2026-12-15 update — the original audit said v10) and
the content *files'* loading, never the runtime model.

### 8.1 Inventory (16 .cs files)

| Group | Types |
|---|---|
| Persistence/Storage | `FileGameSaveSlotStore : IGameSaveSlotStore` (mechanism prefix `File…`) |
| Persistence/Serialization | `GameSaveSerializer` (concrete, no interface; `Serialize(GameSaveSnapshot)`/`Deserialize`; 2026-12-15 update: requires a non-empty persisted progression run ID for current-format snapshots and unique pending-delivery sequence numbers), `SaveFormatException`, internal DTOs `SaveGameEnvelopeDto`, `SaveGamePayloadDto`, `SaveGameServerDto`… (13 `SaveGame*Dto` types) |
| Persistence/Migration | `SaveFormatMigrationPipeline` (internal; `CurrentVersion = 12`, `MigrateV1ToV2`… ordered steps over `JsonObject`, through `MigrateV11ToV12` — grants `tutorial.expansion.first-backdoor` to Tutorial saves that already contain a backdoor; pre-M8 saves still migrate to Freeplay) |
| Content providers | `ActivityCatalogProvider : IActivityCatalogProvider`, `BalanceConfigProvider : IBalanceConfigProvider`, `ProgramCatalogProvider : IProgramCatalogProvider`, `ProgressionCatalogProvider : IProgressionCatalogProvider`, `NarrativeCatalogProvider : INarrativeCatalogProvider` — port-minus-`I` naming; exceptions: `NetworkContentProvider : IInitialNetworkProvider`, `ContentManifestProvider : IGameContentIdentityProvider` (also the shared manifest resolver for all providers) |
| Content glue | `ConditionDefinitionMapper` (static, Content condition → Core `GameCondition`), `FactPayloadFilterValidator` (static) |

### 8.2 Glossary (settled)

| Term / pattern | Meaning in Infrastructure | Naming rule |
|---|---|---|
| `<Concept>Provider` | Implements the Core `I<Concept>Provider` port: loads + validates authored content, maps to Core DTOs | Default: port name minus `I`. Recorded exceptions (I-2): `NetworkContentProvider : IInitialNetworkProvider`, `ContentManifestProvider : IGameContentIdentityProvider` |
| `GameSaveSerializer` | Converts Core `GameSaveSnapshot` ↔ versioned JSON envelope | `Serializer` = format conversion only; storage is the slot store's job |
| `GameSave*Dto` (internal) | Serialized wire shape of one snapshot part | `*Dto` in this project = **serialization shape only**, never crosses the project boundary (mapped to/from Core `GameSave*Snapshot`) — cf. K-2/K-3. Phase-2 rename from today's `SaveGame*Dto` word order (I-1) |
| Content pipeline names | One authored concept across layers: Content `<Concept>ContentDefinition` (root) / `<Concept>Definition` (item) → Core `<Concept>Definition` DTO via `I<Concept>Provider` → Domain bare `<Concept>` in `<Concept>Catalog` | K-4/D-1/C-1 pipeline; namespaces distinguish layers where names coincide |
| Static glue | `ConditionDefinitionMapper`, `FactPayloadFilterValidator` | Internal static adapter helpers (I-3), distinct from Content's public instance `*ContentValidator`s |
| `SaveFormatMigrationPipeline` / `MigrateVxToVy` | Ordered format upgrades | Method pattern `MigrateV<from>ToV<to>` is the frozen convention |
| `File…Store` | Mechanism-named slot-store implementation | Prefix names the mechanism when a second mechanism is conceivable |
| Envelope JSON keys (`formatVersion`, `payload`, …) | The persisted format | Frozen vocabulary (rule 3); renaming a DTO *type* does not rename keys |

### 8.3 Overlaps and decisions

- **I-1 — word order: `GameSave*` vs `SaveGame*`.** Core and the
  serializer say `GameSaveSnapshot`/`GameSaveSerializer`/
  `IGameSaveSlotStore`; the DTO types reverse it (`SaveGameServerDto`,
  `SaveGameEnvelopeDto`).
  **Decision (checkpoint 6): align to `GameSave*Dto`** in phase 2
  (internal types; JSON property names unchanged, so the current save
  format — v12 on `master`, 2026-12-15 update — is untouched).
- **I-2 — provider names diverge from ports in two cases.**
  `NetworkContentProvider` implements `IInitialNetworkProvider`;
  `ContentManifestProvider` implements `IGameContentIdentityProvider`
  and additionally resolves every content filename.
  **Decision (checkpoint 6): keep both names.** Rule recorded:
  implementation = port-minus-`I` by default; a mechanism name may win
  when the port name describes the in-game role rather than the
  mechanism.
- **I-3 — two validator styles.** Content (§4) has public instance
  `*ContentValidator`s; Infrastructure has internal static
  `FactPayloadFilterValidator` + `ConditionDefinitionMapper`.
  **Decision (checkpoint 6): keep**; the distinction (public schema
  validation vs internal adapter glue) is recorded in §8.2. No renames.
- **I-4 — `Dto` suffix scope.** `*Dto` appears only here.
  **Decision (checkpoint 6):** “serialized wire shape” (§8.2); Core use
  of `*Dto` was rejected at K-2 in favour of `*View`/`*Definition`. No
  renames beyond I-1.
- **I-5 — format vocabulary is frozen.** `CurrentVersion`, envelope keys
  and `MigrateVxToVy` steps are persisted-format vocabulary (rule 3).
  **Decision (checkpoint 6):** the phase-2 plan must not rename JSON keys
  or DTO *properties*.

## 9. NullByte.Presentation

WPF executable: views, view models, presentation services, navigation and
the composition root. 81 source `.cs` files + 34 `.xaml` files in the
repository on `master` (2026-12-15 update; generated `obj/` output
excluded). Behavioural conventions already live in `WPF_CONVENTIONS.md`;
this section settles *names* and records where current names deviate
from that document.

### 9.1 Inventory

| Group | Vocabulary found |
|---|---|
| Views (`Views/<feature>/`) | `<Concept>View` XAML+code-behind per feature folder (`Shell`, `Dialogs`, `Dialogue`, `Editor`, `Settings`, `Startup`, `Workspace`); page views inconsistently suffixed (`CoursePageView` vs `BotnetView`, `DarkWebView`); non-view types `MatrixRain`/`MatrixRainSurface` (Startup), `FacilityCard` (reusable control in Workspace). (2026-12-15 update: adds `Dialogue/SystemChannelView`, `Workspace/JournalView` — centre-pane tab beside Terminal, not a page — and `Dialogs/NewGameDialogView`) |
| ViewModels (`ViewModels/<feature>/`) | `<Concept>ViewModel` (`ShellViewModel`, `TerminalViewModel`…), page VMs inconsistently `*PageViewModel` vs `*ViewModel` (see P-2), `ActivityPageViewModelBase`; non-VM helpers inside the folder: `ActivityDisplayFormatter`, `ActivityText`, `CollectionSync`, `WorkspaceSessionTimeDisplay`; `IDebugPanelHost` marker interface in `Shell/`. (2026-12-15 update: adds `Workspace/JournalViewModel` (+ `JournalGuideEntryViewModel` companion in the same file, rule 6); `TerminalViewModel` intercepts the `journal` word as Presentation-local navigation and acknowledges narrative deliveries only after projection (`ProjectOutput`); `WorkspaceMenuViewModel.SetAvailableCapabilities` derives `CanOpen*` visibility from `AvailableCapabilityIds`; `AugmentationsPageViewModel.CanInstallAugmentations` additionally requires `prestige.install`) |
| Services (`Services/`) | `I<Concept>Service` + `Wpf<Concept>Service` implementations (`IUserDialogService`/`WpfUserDialogService`, `IActiveActivityDialogService`/…), mechanism-named `JsonSettingsStore : ISettingsStore`, `ThemeService : IThemeService`, `AutosaveService : IAutosaveControl` (+ `IAutosaveStatus` base, `AutosaveRestoreResult` in same file), `WpfApplicationLifetime` in a file named `WpfApplicationLifecycle.cs` (**file/type mismatch**), data `AppSettings`, enum `AppTheme`, static `GameSpeedOptions`. (2026-12-15 update: `IUserDialogService` gained `SelectNewGameModeAsync` returning Core `NewGameMode?`, implemented by `WpfUserDialogService` over `NewGameDialogView` — replaces the yes/no confirmation for new games) |
| Navigation | `INavigationService`/`NavigationService` (view-model-typed navigation, views resolved by data templates per `WPF_CONVENTIONS.md`) |
| Resources | `Resources/Themes/{Dark,Light}.xaml`, `Styles/{Buttons,Panels,Typography}.xaml`, `Templates/ViewTemplates.xaml`; resource keys are theme-paired vocabulary |

**Namespace split (the section's main finding):** three roots coexist —
`NullByte.Views.*` and `NullByte.ViewModels.*` (no `Presentation`
segment, as literally prescribed by `WPF_CONVENTIONS.md` line 52),
`NullByte.Presentation.Services` / `NullByte.Presentation.Navigation`,
and two files in `ViewModels/Workspace/Activities/` using
`NullByte.Presentation.ViewModels.Workspace.Activities` while their
siblings in the same folder use `NullByte.ViewModels.Workspace`.
`PresentationAssemblyMarker` uses `NullByte.Presentation`. Every other
project's namespaces start `NullByte.<Project>`.

### 9.2 Glossary (settled)

| Term / pattern | Meaning in Presentation | Naming rule |
|---|---|---|
| `<Concept>View` | WPF XAML view (code-behind limited to view-specific behaviour) | `View` here = XAML element; distinct from Core `*View` read models (K-2) |
| `<Concept>ViewModel` | Presentation state + commands for a view; adapts Core contracts | `ViewModel` only in `ViewModels/`; helpers that are not view models do not carry the suffix (P-3) |
| `<Concept>PageViewModel` / `…PageView` | A shell-navigated page | `Page` marks navigated pages (P-2): phase 2 adds it to `BotnetPageViewModel`, `DarkWebPageViewModel`, `CloudServersPageViewModel`, `NetworkMapPageViewModel` (+ views); composed regions (`Stats`, `Terminal`, `WorkspaceMenu`) stay unsuffixed. The journal (`JournalView`/`JournalViewModel`, 2026-12-15 update) is a centre-pane tab beside Terminal — a composed region, correctly unsuffixed |
| Namespace roots | `NullByte.Views.*`, `NullByte.ViewModels.*`, `NullByte.Presentation.Services`, `NullByte.Presentation.Navigation` | Split kept as intentional (P-1); the two outlier files (`ActivityText`, `CollectionSync`) align to `NullByte.ViewModels.Workspace` in phase 2 |
| `Session` (via Core) | The active game session, reached through `IGameSession` | Presentation defines no competing `*Session` type (P-4/K-6) |
| `I<Concept>Service` / `Wpf<Concept>Service` | Presentation service contract + its MahApps/WPF implementation | `Wpf` prefix = implementation touches WPF/MahApps types; contract stays WPF-free (per `AGENTS.md`) |
| `<Mechanism>Store` | Persistence-mechanism implementation (`JsonSettingsStore`) | Cf. Infrastructure `File…Store` (I-4 pattern) |
| `Service` (R-2) | Long-lived application service owned by the composition root (`AutosaveService`, `ThemeService`) | Same meaning as §7.2: owns lifecycle, not per-view state |
| Resource keys | Theme brush/style keys in `Resources/Themes|Styles` | Keys must exist in both themes; `DynamicResource` consumers |

### 9.3 Overlaps and decisions

- **P-1 — namespace roots split three ways.** `NullByte.Views.*` /
  `NullByte.ViewModels.*` vs `NullByte.Presentation.*`.
  **Decision (checkpoint 7): keep the short roots.**
  `NullByte.Views.*` / `NullByte.ViewModels.*` remain (as prescribed by
  `WPF_CONVENTIONS.md`); `NullByte.Presentation.Services` /
  `.Navigation` also remain — the split is recorded as intentional.
  The two outlier files (`ActivityText`, `CollectionSync`), which use
  `NullByte.Presentation.ViewModels.Workspace.Activities` against their
  folder siblings' `NullByte.ViewModels.Workspace`, are aligned to the
  sibling namespace in phase 2.
  **Superseded in part by §11 (O-4):** the folder/namespace review
  reversed the alignment direction for Activities — all nine VMs take
  the `.Workspace.Activities` namespace the folder declares, and the
  views tree mirrors it. The short roots themselves are unaffected.
- **P-2 — `Page` suffix appears on some pages only.**
  `CoursePageViewModel`/`WorkPageViewModel`/`AugmentationsPageViewModel`
  vs `BotnetViewModel`/`DarkWebViewModel`/`CloudServersViewModel`/
  `NetworkMapViewModel` — all are navigated workspace pages.
  **Decision (checkpoint 7): `Page` marks a shell-navigated page.** Add
  it where missing (`BotnetPageViewModel`, `DarkWebPageViewModel`,
  `CloudServersPageViewModel`, `NetworkMapPageViewModel` + views).
  `StatsViewModel`/`TerminalViewModel`/`WorkspaceMenuViewModel` are not
  pages (composed regions) and stay unsuffixed.
  **(2026-12-15 update:)** the journal added since the audit is a
  TERMINAL/JOURNAL centre-pane tab hosted by `WorkspaceViewModel`, like
  `TerminalViewModel` — correctly no `Page` suffix, and Batch 7 must
  not rename it. The `journal` terminal word is intercepted in
  `TerminalViewModel` as Presentation-local navigation; it is not a
  Core terminal routine (§6), so K-1 is unaffected.
- **P-3 — minor mismatches.** (a) `WpfApplicationLifecycle.cs` contains
  `WpfApplicationLifetime` — rename the file to match the type.
  (b) Non-view-model helpers (`ActivityDisplayFormatter`, `ActivityText`,
  `CollectionSync`, `WorkspaceSessionTimeDisplay`) live in `ViewModels/`
  without the suffix (correct names, surprising folder) — keep names;
  folder placement is phase-2 organisation. (c) `AutosaveRestoreResult`
  shares `AutosaveService.cs` — keep (cf. D-6). (d) `IDebugPanelHost`
  in `ViewModels/Shell/` is a marker contract, fine as-is.
  **Decision (checkpoint 7):** (a) only — rename the file to
  `WpfApplicationLifetime.cs`; (b)–(d) recorded as accepted.
- **P-4 — `Session` in Presentation.** Editor documents/sessions refer
  to the game session via Core `IGameSession` (K-6); no competing
  Presentation `*Session` type exists. **Decision (checkpoint 7):**
  recorded; no action.
- **P-5 — doc already settles most of this.** `WPF_CONVENTIONS.md`
  defines folder/feature organisation, view vs view-model duties,
  data-template resolution and dialog/settings vocabulary. This section
  adds only the namespace/Page/suffix rules above. **Decision
  (checkpoint 7):** no change to `WPF_CONVENTIONS.md` line 52 — P-1 kept
  the short roots it prescribes; phase 2 adds only the P-2 `Page` rule
  there if a conventions update happens anyway.

## 10. Implementation plan (phase 2 — renames)

Findings for all seven projects are complete (§3–§9). Phase 2 executes the
recorded decisions as **one batch per project**, in dependency order, each
on its own focused branch (`refactor/vocabulary-<project>`) with its own
verification pass. No batch renames serialized names (save JSON keys,
content JSON keys, fact-ID strings, `ScriptApiException.Code` values);
type/member renames only, except where a batch explicitly says otherwise.

**Per-batch verification (every batch):**

1. `dotnet build NullByte.slnx` — exact affected test project first
   (`dotnet test NullByte.<Project>.Tests`), then the full solution test
   suite.
2. `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
3. `Architecture.Tests` green (namespace/dependency changes, esp. D-5).
4. Grep for each old name across the solution (including `.xaml`,
   `Content/*.json` *type* references, tests and docs): zero hits outside
   `DECISIONS.md` history and this specification.
5. Save-compatibility spot check: load the newest pre-change autosave
   fixture if present; confirm JSON key set is byte-identical in shape
   (keys/order of the payload DTO's properties unchanged — `SaveGamePayloadDto`
   today, `GameSavePayloadDto` after Batch 6).
6. Update `CODEBASE.md`/`ARCHITECTURE.md` terms touched by the batch in
   the same batch; no `DECISIONS.md` churn per batch (one entry when the
   programme completes, §10.10).

### 10.1 Batch 1 — Domain (D-1, D-2, D-5, D-8)

| Rename | Notes |
|---|---|
| `CourseDefinition`→`Course`, `FacilityDefinition`→`Facility`, `JobRankDefinition`→`JobRank`, `CareerDefinition`→`Career`, `CompanyDefinition`→`Company`, `CrimeDefinition`→`Crime` | `Activities/ActivityDefinitions.cs` |
| `FactionDefinition`→`Faction`, `AugmentationDefinition`→`Augmentation` | `Progression/ProgressionDefinitions.cs` |
| `Employment`→`EmploymentState` | `GameState.Employment` property renamed to match or kept — decide in batch; type name is not serialized |
| `AugmentationModifier`→`AugmentationEffectKind` | **Gate:** first grep save/content serialization for enum member names; if serialized, needs a migration or drop to glossary-only (D-8) |
| `DomainAssemblyMarker` namespace `NullByte.Core`→`NullByte.Domain` | Verify `Architecture.Tests` references first (D-5) |

Consumers updated in-batch: Core `GameFactory`/mappers/queries, Scripting
adapters, Presentation (via Core DTOs only). Verification: Domain.Tests +
Core.Tests focused run.

### 10.2 Batch 2 — Content (C-1, C-2)

| Rename | Notes |
|---|---|
| Item types drop `Content`: `ServerContentDefinition`→`ServerDefinition`, `ConnectionContentDefinition`→`ConnectionDefinition`, `ActivityCourseContentDefinition`→`ActivityCourseDefinition` (×6 activity items), `FactionContentDefinition`→`FactionDefinition`, `FactionRequirementsContentDefinition`→`FactionRequirementsDefinition`, `AugmentationContentDefinition`→`AugmentationDefinition` | Roots keep `*ContentDefinition`. **Exception:** `BalanceConfigContentDefinition` keeps its name (C-4) |
| `BalanceContentValidationError`/`ActivityContentValidationError` gain `Code`, move to own files `Balance/BalanceContentValidationError.cs`, `Activities/ActivityContentValidationError.cs` | Shape `(Code, Path, Message)` |

JSON files and keys unchanged (C-3). Also (organisation, §11 O-2 — may be
a separate commit in this batch): fold the 1-file `Facts/` folder
(`FactPayloadFilterDefinition`) into `Conditions/`.
Verification: Content.Tests + Infrastructure.Tests (providers map the
renamed types).

### 10.3 Batch 3 — Core (K-1, K-3)

| Rename | Notes |
|---|---|
| `Terminal.ICommand`→`IRoutine`, `CommandContext`→`RoutineContext`, `ICommandDispatcher`→`IRoutineDispatcher`, `ICommandCompleter`→`IRoutineCompleter`, `CommandDescriptor`→`RoutineDescriptor`, `CommandArgumentDescriptor`→`RoutineArgumentDescriptor`, `CommandRegistry`→`RoutineRegistry`, `CommandRegistryFactory`→`RoutineRegistryFactory` | Player-facing terminal words unchanged |
| `FactionCatalogEntry`→`FactionDefinition`, `FactionRequirementsEntry`→`FactionRequirementsDefinition`, `AugmentationCatalogEntry`→`AugmentationDefinition` | `ProgressionCatalog` members (K-3) |
| Split `Gameplay/` (75 `.cs` files on `master`, one namespace) into area sub-namespaces + folders: `ServerActions`, `Networking`, `Activities`, `Botnet`, `CloudServers`, `Progression`, `Catalogs` (providers/DTOs/mappers); `GameFactory`/`ServerTargetResolver`/randomness stay at the root | §11 O-1. Namespace changes — consumers updated in-batch. (2026-12-15 update: `GameFactory` now also composes `CapabilityActorPolicy` and registers `GetJournalGuideQueryHandler`; both stay covered by this batch's consumer sweep) |
| Merge `Facts/` (1 file, `FactPayloadFilter`) into `Conditions/` | §11 O-2 (singleton folder) |

Pipeline `ICommand`/`CommandContext` untouched. Verification: Core.Tests
(largest suite of the programme) + Architecture.Tests.

### 10.4 Batch 4 — ScriptApi (S-2, S-4) — player-visible

| Rename | Notes |
|---|---|
| `ScriptBotnetPurchaseResult`→`ScriptBotnetActionResult`; `FailureMessage`→`Message` on `ScriptBotnetPurchaseResult`/`ScriptCloudActionResult` | Bool-style family unified |
| `TargetHostname`→`Hostname` on `ScriptHackResult`/`ScriptGrowResult`/`ScriptWeakenResult`/`ScriptBackdoorResult`/`ScriptNukeResult` (2026-12-15 update: Backdoor/Nuke included — see S-4) | |

**Breaks player scripts** using those members — the only batch that does.
Release-note it; `Scripts/` samples and Scripting.Tests updated in-batch.
Verification: Scripting.Tests.

### 10.5 Batch 5 — Scripting (R-1, R-3)

| Rename | Notes |
|---|---|
| `IncludeScanner`→`ScriptIncludeScanner`, `IncludeResolver`→`ScriptIncludeResolver`, `IncludeDirective`→`ScriptIncludeDirective`, `IncludeGraph`→`ScriptIncludeGraph` | Internal only |
| (optional, R-3) `ScriptApiAdapterCloudExtensions`→`ScriptCloudServerRamExtensions` | Include only if touched anyway |

Verification: Scripting.Tests.

### 10.6 Batch 6 — Infrastructure (I-1)

| Rename | Notes |
|---|---|
| `SaveGame*Dto`→`GameSave*Dto` (13 internal DTO types on `master`) | Property names/JSON keys unchanged — current format v12 untouched (I-5) |
| Flatten `Persistence.{Migration,Serialization,Storage}` namespaces into `NullByte.Infrastructure.Persistence` (folders may remain or flatten with them) | §11 O-3 (1-file namespaces, three deep) |

Verification: Infrastructure.Tests + a save/load round-trip test.
Pre-flight: confirm no reflection over DTO type names.

### 10.7 Batch 7 — Presentation (P-1 outliers, P-2, P-3)

| Rename | Notes |
|---|---|
| All `ViewModels/Workspace/Activities/` VMs → namespace `NullByte.ViewModels.Workspace.Activities`; activity views move to `Views/Workspace/Activities/` (namespace `NullByte.Views.Workspace.Activities`) | Folder = namespace on both trees (P-1 as superseded by §11 O-4) |
| `App.xaml.cs` namespace `NullByte`→`NullByte.Presentation` (+ XAML `x:Class`); `MatrixRain`/`MatrixRainSurface` → `NullByte.Views.Startup` | §11 O-4 anomalies |
| `BotnetViewModel`→`BotnetPageViewModel`, `DarkWebViewModel`→`DarkWebPageViewModel`, `CloudServersViewModel`→`CloudServersPageViewModel`, `NetworkMapViewModel`→`NetworkMapPageViewModel` (+ matching `*View` types, XAML `x:Class`, `ViewTemplates.xaml`) | (2026-12-15 update: `JournalView`/`JournalViewModel` and `NewGameDialogView` were added after the audit and already conform — centre-tab region and dialog, no renames) |
| File `WpfApplicationLifecycle.cs`→`WpfApplicationLifetime.cs` | Type name already correct (P-3) |

Verification: Presentation.Tests + manual smoke run (`dotnet run --project
NullByte.Presentation` on Windows).

### 10.8 File and folder organisation (rules 6 and §11)

After (or interleaved with, but in separate commits from) each project's
rename batch, apply the hybrid file rule of rule 6 and the folder/
namespace decisions of §11 to that project:
split filename-mismatched and unrelated-substantial multi-type files;
leave sanctioned banks (DTO schemas, hierarchies, tiny companions)
grouped. Pure file moves — C# semantics unchanged (XAML `x:Class` files
in Presentation keep their pairing), so verification is build + test
only, no behavioural check needed beyond the batch's normal gate.

### 10.9 Sequencing and risks

Order 1→7 follows dependency direction (Domain → Content → Core →
ScriptApi → Scripting → Infrastructure → Presentation) so each batch
compiles against the already-renamed layers below it. Batches are
independent branches; they may be stacked (each based on the previous) or
rebased onto `master` sequentially — do not run them in parallel branches,
since Core/Scripting/Presentation touch overlapping files.

Risks:

- **Player scripts (Batch 4):** the only intended breakage. Mitigation:
  none available beyond release notes; `Code` strings unaffected.
- **XAML `x:Class` (Batch 7):** namespace/type renames must change XAML
  in the same commit or the build fails loudly — acceptable.
- **Reflection by name:** `ScriptRunner` reflects over the *generated*
  wrapper type (`ScriptCompiler.ScriptTypeName`), not over renamed types;
  re-grep before Batches 5–6.
- **AugmentationEffectKind gate (Batch 1):** if enum member names are
  serialized in saves/content, either add a migration (next format
  version after current v12, i.e. v13) or reduce D-8 to a glossary
  note. Decide from evidence, not preference.
- **Doc drift during the programme:** `ARCHITECTURE.md`/`CODEBASE.md`
  mention `Employment`, Terminal `ICommand`, `GameDynamicView` etc.;
  each batch updates the terms it renames (verification step 6).

### 10.10 Close-out (after Batch 7)

1. Add a `DECISIONS.md` entry recording this specification, the
   checkpoint decisions D/C/S/K/R/I/P, and the save-format guarantee.
2. Mark this document's status line “complete”; remove per-section
   “proposed” wording where a decision superseded it.
3. Full gate: restore + format-verify + Release build + full test suite
   (mirrors CI).
4. Documentation consolidation (§12) executed as its own docs-only batch
   before or after the code batches; it must not share a commit with a
   rename batch.

## 11. Folder and namespace organisation

Reviewed per project after the naming audit: does the folder tree match
the namespace tree, and is the granularity (files per namespace) navigable?
The repo convention — folder path = namespace suffix, one folder per
namespace — holds almost everywhere; the exceptions and the two
granularity extremes are recorded here. Decisions are **O-1…O-5**,
executed inside the owning project's §10 batch as separate commits where
noted.

| Project | Folder ↔ namespace today | Verdict |
|---|---|---|
| Domain | 10 folders, namespace-identical; root `GameState` (2026-12-15 update: +`Narrative/` for `DialogueHistoryState`) | Keep. `Gameplay/` name is vague (BalanceConfig + formulas + mechanics) but renaming is cosmetic churn — **not** done (O-5). Marker fix is D-5 |
| Content | 7 folders, namespace-identical | Keep, minus singleton `Facts/` (O-2) |
| ScriptApi | Flat: 13 files, one namespace, no folders | Keep exactly as-is — the flat tree *is* the `nb` surface (O-5) |
| Core | `GameRuntime/`, `Terminal/`, `Persistence/<Stage>` aligned; **`Gameplay/` = 75 `.cs` files, one namespace** mixing ≥6 areas; singleton folders `Conditions`, `Facts`, `Lifecycle` | Split `Gameplay` by area (O-1); merge `Facts`→`Conditions` (O-2); keep stage-split `Persistence` |
| Scripting | `Adapters`/`Compilation`/`Runtime`, aligned | Keep (O-5). Large files are a rule-6 matter, not folders |
| Infrastructure | `Content` flat (9); `Persistence/{Migration,Serialization,Storage}` 1–3 files each, namespaces 3 deep | Flatten persistence namespaces (O-3) |
| Presentation | `Views/`+`ViewModels/` by feature (per `WPF_CONVENTIONS.md`); anomalies: `App` in bare `NullByte`, `MatrixRain*` in `Presentation.Views.Startup` vs siblings' `NullByte.Views.Startup`, Activities VMs in a subfolder without the sub-namespace and views flat | Fix anomalies; namespace = folder on both trees (O-4) |

- **O-1 — split Core `Gameplay` by area.** Sub-namespaces/folders
  `ServerActions`, `Networking`, `Activities`, `Botnet`, `CloudServers`,
  `Progression`, `Catalogs` (the five `I<Concept>Provider` ports + DTOs +
  mappers); `GameFactory`, `IGameFactory`, `ServerTargetResolver`,
  `GameFactVocabulary`, `CapabilityAvailability`, `Randomness/` stay at
  the `Gameplay` root. Mirrors Domain's feature folders; consumers use
  per-type `using`s, updated inside Batch 3.
- **O-2 — merge singleton `Facts` folders.** Content: `FactPayloadFilterDefinition`
  → `Conditions/`. Core: `FactPayloadFilter` → `Conditions/`. (A payload
  filter is a condition-shaped construct; a one-file namespace earns
  nothing.) `Lifecycle/` (one port interface) stays — ports legitimately
  sit alone.
- **O-3 — flatten Infrastructure persistence namespaces.**
  `NullByte.Infrastructure.Persistence.{Migration,Serialization,Storage}`
  → `NullByte.Infrastructure.Persistence`. Folders may flatten with them
  or remain as pure browsing aids; the namespace is what consumers see.
- **O-4 — Presentation alignment.** (a) `App.xaml.cs`: `NullByte` →
  `NullByte.Presentation` (+ XAML `x:Class`). (b) `MatrixRain`,
  `MatrixRainSurface`: → `NullByte.Views.Startup`. (c) Activities:
  all nine VMs → `NullByte.ViewModels.Workspace.Activities`; activity
  views move under `Views/Workspace/Activities/` with namespace
  `NullByte.Views.Workspace.Activities`. Supersedes the outlier-fix
  direction in P-1 (short roots themselves unchanged).
- **O-5 — explicit no-change list.** Domain folders (incl. `Gameplay/`
  name), ScriptApi flat layout, Scripting's three folders, Content's
  remaining folders, Core `Files/`, `Persistence/<Stage>`, `Terminal/`
  and `GameRuntime/` trees, Presentation's `Views`/`ViewModels` split
  and `Resources/` layout. Test projects follow their production
  project's moves mechanically (`*.Tests` mirrors production folders).

## 12. Documentation consolidation

The root holds 19 Markdown files on `master` (~90k words by whitespace
count; 20 including this specification). (2026-12-15 update: two new
specifications landed on `master` since the original audit —
`NETWORK_MAP_SPECIFICATION.md` and
`SCRIPT_COMMUNICATION_SPECIFICATION.md` — and are in the `NullByte.slnx`
Specs folder alongside EDITOR/M8/SCRIPT_OUTPUT; a merge of this branch
must retain this document's own Specs entry next to them.) Audit
finding: the main
risk is not volume but **the same fact maintained in 2–4 places**
(architecture invariants + feature narration, milestone prose, M8 design,
build/test conventions), plus accreted tail sections and two files that
contain two documents. `wiki/` is generated (8-file curated subset copied
by `.github/workflows/wiki.yml` on push to `master`) — never edited by
hand; changes go to the root files and the workflow's list.

### 12.1 Per-file findings and dispositions

| File | Finding | Disposition |
|---|---|---|
| `ARCHITECTURE.md` | Invariants/contracts mixed with feature narration (M7.x/M9 slice-by-slice) and a ~600-word opening paragraph recounting M1→M9 history; tail sections duplicate CODEBASE. (2026-12-15 update: capability/journal narration added since the audit — `CapabilityActorPolicy` composition, ScriptApi adapter gate, journal query — mostly accurate, but adds to the narration load) | Shrink to invariants, contracts, boundaries, rationale. Feature narration lives in CODEBASE only; history belongs in DECISIONS/ROADMAP |
| `CODEBASE.md` | The map — but its tail (M7.6–M7.9, autosave, balance) duplicates ARCHITECTURE's tail. (2026-12-15 update: journal/capability entries added at the map head, but the M7.9 tail still says the WPF journal page is “outstanding” — now stale) | Becomes the *single* home for feature narration (receives what ARCHITECTURE sheds); its own duplicated-with-ARCH text deduplicated |
| `IMPLEMENTATION_PLAN.md` | All 10 milestone headings shared with ROADMAP; accreted appendix sections (activity pipeline, balance) duplicate ARCH/CODEBASE tails. (2026-12-15 update: header and M8 section now record M1–M9 implemented, M8.1–M8.6 complete) | Canonical for scope + acceptance criteria per milestone; drop duplicated status prose to ROADMAP, drop/point the accreted appendices |
| `ROADMAP.md` | Milestone prose duplicated from the plan. (2026-12-15 update: its status line is now demonstrably stale — still “M8 in progress… WPF/ScriptApi enforcement still pending” while M8_SPECIFICATION/IMPLEMENTATION_PLAN record M8 complete; prime evidence for the status-only disposition) | Status only: milestone, status, link into IMPLEMENTATION_PLAN. Duplicated prose deleted |
| `NARRATIVE.md` | **Two documents in one file** (still true after the M8 merge): runtime design (§§1–6) + story bible (§§1–10), under two H1s; design half overlaps M8_SPECIFICATION. (2026-12-15 update: status line now records M8.1–M8.5 implemented, M8.6 “awaiting runtime verification” — itself slightly behind M8_SPECIFICATION v1.1’s “complete”) | Split in the docs batch: story bible stays; design half replaced by a pointer to M8_SPECIFICATION (DOC-1, unblocked) |
| `M8_SPECIFICATION.md` | Approved specification, **implementation complete** (v1.1, 2026-12-15: M8.1–M8.6 complete/runtime-verified, save format v12); overlaps NARRATIVE design half, ARCHITECTURE facts section, plan M8 section | **Canonical M8 design** (DOC-1); its slice-status table was the status source during implementation — ARCHITECTURE/plan mentions become pointers; with implementation complete it becomes the historical design record |
| `AGENTS.md` ↔ `DEVELOPMENT.md` | Build/test/format commands, test naming, test-`Infrastructure/` rule, branch workflow stated in both. (2026-12-15 update: AGENTS’ milestone line is stale — “M8.6 … in progress on `feature/m8-6-…`” vs M8 complete on `master`) | DEVELOPMENT canonical for commands/conventions; AGENTS keeps always-load-critical rules + pointers only; milestone status should live in ROADMAP/M8_SPECIFICATION, not AGENTS |
| `NullByte Game Design Document.md` | Vision/mechanics strong; §4 technical architecture is console-era (e.g. §4.4) and §5 milestones duplicate ROADMAP/PLAN | Keep design content; replace §4/§5 with pointers to ARCHITECTURE/ROADMAP |
| `EDITOR_SPECIFICATION.md` | 666+ lines, phases implemented (status header exists — “Phases 0–3 implemented” — but no “historical” label; changed-on-disk badge behaviour updated in place since the audit); restated in summary by ARCHITECTURE + CODEBASE | Add “implemented — historical” header; ARCHITECTURE summary remains the live description |
| `SCRIPT_OUTPUT_SPECIFICATION.md` | Planned-spec shape (current state → new semantics → deferred); Draft v0.4, still unimplemented | Keep as-is until implemented, then same treatment as EDITOR_SPEC |
| `NETWORK_MAP_SPECIFICATION.md` | **New since the audit (2026-12-15):** proposal (not implemented), Presentation-only redesign of `NetworkMapView`; in the slnx Specs folder, absent from README index and wiki list | Same planned-spec treatment as SCRIPT_OUTPUT_SPEC; add to README index in the docs batch |
| `SCRIPT_COMMUNICATION_SPECIFICATION.md` | **New since the audit (2026-12-15):** Draft v0.1 for review — proposed `nb.Queues` inter-script FIFO queues (Scripting-owned registry, ephemeral persistence); would add player-visible ScriptApi vocabulary (§5) if accepted; in the slnx Specs folder, absent from README index and wiki list | Keep as-is until decided/implemented; if accepted, §5 gains a `Queues` sub-API entry and R/S decisions need a checkpoint |
| `README.md` | Index lists 9 docs and misses the rest (`M8_SPECIFICATION.md`, `EDITOR_SPECIFICATION.md`, `SCRIPT_OUTPUT_SPECIFICATION.md`, `LEGACY_GAP_ANALYSIS.md`, plus since the audit `NETWORK_MAP_SPECIFICATION.md`, `SCRIPT_COMMUNICATION_SPECIFICATION.md` and this specification); status paragraph still stuck at M7.1/M7.2 era | Refresh index (all root docs except the two ad-hoc files below) + status |
| `LEGACY_GAP_ANALYSIS.md` | Point-in-time `master` vs `Version0_8` snapshot; decays as gaps close. (2026-12-15 update: a header identifying the M9 `beacdc7` snapshot baseline now exists, but TL;DR bucket (1) — “the entire M8 narrative/progression runtime” missing — is now false) | Fold still-open items into ROADMAP when M10 reaches them, then retire the file |
| `MiscInfo.md` | 21-line fragment (health-monitor log format) | **Keep as-is** — owner's ad-hoc file (DOC-3) |
| `AIPromptsTemplate.md` | 19-line template the feature-workflow skill distils | **Keep as-is** — owner's ad-hoc file (DOC-3) |
| `wiki/` (generated) | 8-file subset; omits `WPF_CONVENTIONS.md`, this specification | Add both to the `wiki.yml` list (DOC-2) |

### 12.2 Decisions

- **DOC-1 — Narrative/M8 canonicalisation: deferral lifted (updated
  2026-12-15 after merging `master`; refreshed again the same day
  against `master` `bef87837`).** Originally deferred while
  `M8_SPECIFICATION.md` was still being worked on, with the trigger
  “specification stabilises / implementation starts”. That trigger has
  fired and gone further: the specification is approved and the
  implementation is **complete** (v1.1: M8.1–M8.6 complete/runtime-
  verified, including the journal (M8.5) and persistence/prestige
  hardening (M8.6) that were pending at the original audit).
  **Decision: `M8_SPECIFICATION.md` is the canonical M8 design** (now
  also a completed historical record). In the docs batch (§12.1):
  `NARRATIVE.md`'s design half is replaced by a pointer to it (story
  bible unchanged), ARCHITECTURE keeps only its boundary paragraph,
  IMPLEMENTATION_PLAN's M8 section defers to it for design and keeps
  scope/acceptance only. ROADMAP/AGENTS status lines must be corrected
  in the same batch (§12.1).
- **DOC-2 — core-docs dedup + small bundle approved.** ARCHITECTURE /
  CODEBASE / IMPLEMENTATION_PLAN / ROADMAP per §12.1 (one home per fact:
  plan = scope/criteria, roadmap = status, architecture = invariants,
  codebase = map); GDD §4/§5 → pointers; EDITOR_SPEC historical header;
  LEGACY_GAP date/status header (fold-in later); README refresh;
  `wiki.yml` gains `WPF_CONVENTIONS.md` + `REFACTORING_SPECIFICATION.md`.
- **DOC-3 — ad-hoc files exempt.** `MiscInfo.md` and
  `AIPromptsTemplate.md` are the owner's personal working files: kept
  as-is, excluded from the README index requirement and from any
  consolidation. Renaming/moving them is out of scope.
- **DOC-4 — execution.** One docs-only batch (own branch
  `docs/consolidation`, §10.10 item 4), after the code batches settle
  terminology — so the batch renames new vocabulary correctly the first
  time instead of being redone. Verification: every internal `*.md`
  link/mention resolves (`grep` for moved headings/files), `wiki.yml`
  list matches the intended subset, README index complete.

