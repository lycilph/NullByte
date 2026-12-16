> **Historical record — implemented.** M8.1–M8.6 are complete. This document preserves the approved design and implementation acceptance record; it is not maintained as a description of current behavior. Consult `ARCHITECTURE.md`, `CODEBASE.md`, `ROADMAP.md` and the implementation for the current system.

# M8 — Progression, Facts and Narrative Runtime

**Status:** Approved specification — implementation complete; final runtime verification accepted  
**Date:** 2026-12-15  
**Scope:** Complete progression, facts and narrative runtime for the WPF implementation

**Revision note (v1.1):** Records M8.6 completion and runtime verification. M8.5 narrative deliveries are acknowledged only after terminal projection. M8.6 adds save-format v12 migration for existing Tutorial saves with a backdoor, preserves Tutorial/Freeplay mode through prestige, hardens narrative delivery ordering, and refreshes augmentation availability when live faction reputation crosses an offer threshold. This document is retained as a historical design and acceptance record, not as a maintained specification of current behavior.

### Implementation status — 2026-12-15

| Slice | Status | Implemented on the feature branch |
|---|---|---|
| M8.1 — Facts and content foundations | Implemented; content migration registration awaits a real content upgrade | Typed gameplay facts and producers, progression content models/provider, progression fact processing, and production composition of the progression processor. Authored dialogue loading and image catalog integration are implemented in M8.4.4. `GameSaveRestorer` supports chained content migrations. Production WPF composition currently supplies no concrete `IGameSaveMigration`; the active content remains at its initial version and no state transformation is currently required. A no-op migration is intentionally not registered. Add and register a deterministic migration, with production composition coverage, when an authored content-version change actually requires one. |
| M8.2 — Progression and capabilities | Implemented (runtime) | Tutorial/Freeplay-aware capability derivation, authored grants and unlock conditions, terminal command filtering, and a shared `CapabilityActorPolicy` composed with `ScriptRestrictedActorPolicy`. The policy enforces capability requirements for typed terminal, WPF and ScriptApi actions while preserving the existing script deny-list and unrestricted Freeplay behavior. ScriptApi read-only queries and direct process operations are authorized at the adapter boundary; unmapped queries are rejected. WPF workspace menu entries for Botnet, Cloud Servers, Work, Study, Training, Crime, Factions and Augmentations are hidden until their corresponding capabilities are available. The legacy capability map is restored for network inspection, botnet, cloud, activities, SYSTEM dialogue, factions and augmentations: botnet/activities/SYSTEM unlock after the first script; cloud after the first botnet node; factions/augmentations/prestige after the first backdoor. A Core-owned immutable journal-guide query now projects 15 capability-filtered guide entries, splitting script execution, process inspection and process control so the guide never advertises locked process commands. The WPF journal page is implemented under M8.5 (see DECISIONS ## 52). |
| M8.3 — Narrative events, discoveries and delivery | Complete | Authored SYSTEM events for the supported network, access, file, script, infrastructure and activity facts; typed-fact matching and filters; file discovery seeding and one-time read recording; permanent discovery IDs; terminal transcript delivery after command output and typed acknowledgement; immutable-view projection; save/restore of pending and acknowledged deliveries. Production content loading, discovery persistence, file seeding, Freeplay suppression, transcript delivery and output ordering have regression coverage. |
| M8.4 — Dialogue runtime and SYSTEM channel | Complete | Domain/Core dialogue runtime, Scene eligibility scheduling, immutable pending-scene projections, v11 dialogue-history persistence and narrative-delivery queue serialization, catalog validation and prestige retention are implemented. The seven legacy Topics and three Scenes are authored in `dialogue.json`; the separate `images.json` catalog is loaded and validated. M8.4.5 includes shell-level full-window navigation, runtime-backed entry list and conversation view, reply-path completion and replay, catalog-backed hero artwork, the reusable theme-aware Matrix rain surface, a centred 640px reading column, context-aware Escape navigation, and dispatcher-safe asynchronous conversation loading/completion. All seven Topics and three Scenes have been play-tested. Final Release CI passed formatting, build (0 warnings/errors), architecture checks and all 1,075 tests. |
| M8.5 — Journal and remaining WPF integration | Complete | Core journal-guide query (including granting-milestone name and path order per entry) and the WPF Briefing Path journal are implemented. Narrative transcript entries carry stable delivery IDs and are acknowledged only after projection into the terminal view model's dispatcher-owned observable collection. The user has play-tested the completed journal/terminal integration and reports that navigation, interaction, theme presentation and gameplay behaviour appear correct. GitHub Actions passed restore, formatting, build and the full test suite for the final implementation. |
| M8.6 — Persistence, prestige and hardening | Complete; runtime verified | Save format v12 migrates pre-existing backdoors into `tutorial.expansion.first-backdoor` for Tutorial saves while preserving pre-M8 Freeplay. Current-format serialization requires a persisted progression run ID. Prestige creates its baseline in the current progression mode; regression tests cover both Freeplay preservation and Tutorial run reset. Production restore validates saved program and milestone IDs, faction and augmentation references, and pending narrative event/discovery references against the active catalogs. Narrative queue serialization and restore reject duplicate sequence numbers, reject acknowledgements from another run, and restore pending deliveries in sequence order. A serializer→restorer regression test verifies pending delivery retry after a pre-ack crash and suppression after a persisted acknowledgement. Augmentation offers refresh when live seller-faction reputation crosses a requirement threshold, without refreshing on every simulation tick. The user confirmed prestige and the reputation-triggered availability update during play-testing. GitHub Actions run [#49611384964](https://github.com/lycilph/NullByte/actions/runs/49611384964) passed restore, formatting, build and tests. |

M8.2 retains regression coverage for capability grants, Freeplay availability, cyclic unlock conditions, purchase requirements, command visibility and locked-command dispatch. The Version0_8 audit informed the command and ScriptApi mappings and the journal entry content. `CapabilityActorPolicy` composes with the script deny-list at the central command boundary and rejects mapped commands if their capability definition is missing. ScriptApi queries and direct process operations are authorized at the adapter boundary because `IGameQueries` and the script launcher intentionally remain actor-neutral; an empty capability projection grants no access. The only current player-facing gameplay action outside those boundaries is prestige installation, which is explicitly gated by `prestige.install` in the Augmentations workspace. The journal query is implemented in Core with its WPF Briefing Path page under M8.5.

The user has accepted the M8.3 play-test and confirmed that the opening sequence now works as expected, including filesystem access after the first successful hack. The first resolved hack in a new Tutorial or Freeplay progression run is guaranteed to succeed regardless of its calculated chance. The guarantee is consumed only when a valid hack resolves, is not consumed by rejected or cancelled operations, and resets when a new progression run starts. Its state is persisted; saves that predate the field treat the guarantee as already consumed. The normal random roll is still consumed, preserving subsequent random-sequence behavior. Domain, Core and persistence regression tests cover these rules.

M8.3 now includes authored SYSTEM events for server discovery, analysis, connection, root access, successful hacks, backdoors, file creation, script launch, botnet/cloud purchases and supported activities; unsuccessful hacks and crimes are filtered out. The Core pipeline processes file-read facts against authored discovery definitions, seeds discovery files into new-game VFS instances without overwriting restored files, and records discoveries with permanent IDs. Freeplay suppresses tutorial messages while recording discoveries as already seen. TerminalSession consumes pending deliveries from immutable game views, defers deliveries produced during command execution until command output has been appended, presents them using the narrative transcript style, then acknowledges them through the existing typed command. Pending and acknowledged delivery state remains covered by save/restore. GitHub Actions run [#49246267235](https://github.com/lycilph/NullByte/actions/runs/49246267235) passed restore, formatting, build and tests for the implementation and focused regression coverage. A production-content loading test and an array-placeholder rendering test are included in the final verification revision.

M8.4.1 has implemented `DialogueHistoryState` in Domain, Core dialogue query/command contracts, graph-path resolution, conditional additions (including tentative choices within the current path), atomic path validation before completion, and Topic/Scene completion semantics. M8.4.2 adds `DialogueSceneEligibilityFactsProcessor` after progression processing, so a milestone completed in the current pass can make a Scene pending immediately. Eligibility is reevaluated on empty-fact passes, Scenes are queued once, and Freeplay suppresses Scene scheduling in line with the legacy dialogue service. Pending Scene IDs and authored notices are projected from the same authoritative dialogue history; TerminalSession displays notices from that immutable projection, including after restore, without acknowledging or consuming the Scene. Focused Core and Terminal tests cover eligibility, same-pass milestone unlocks, duplicate suppression, restored notices and command-output ordering. GitHub Actions run [#49301851971](https://github.com/lycilph/NullByte/actions/runs/49301851971) passed restore, formatting, build and tests for the current M8.4.2 implementation.

M8.4.3 extends `GameSaveSnapshot` and the current save DTO to persist completed dialogue entry IDs, committed reply paths and pending Scene IDs. The save format is now v11, with a v10→v11 migration that defaults the new dialogue and narrative-delivery collections to empty while preserving any values already present. The serializer now also persists the M8.3 pending and acknowledged narrative-delivery queue; this closes the earlier gap where Core captured that state but JSON saves omitted it. `GameSaveRestorer` restores dialogue state and, in production, validates completed/pending IDs and committed reply paths against the loaded narrative catalog. Prestige retains completed dialogue and permanent narrative deliveries/acknowledgements, while clearing pending Scenes and run-scoped deliveries. Tests cover snapshot capture, JSON roundtrip, v10 migration, delivery restoration, dialogue catalog validation and prestige boundaries. GitHub Actions run [#49305527450](https://github.com/lycilph/NullByte/actions/runs/49305527450) passed restore, formatting, Release build (0 warnings/errors), architecture checks and all 1,050 tests.



M8.4.4 ports the supported Version0_8 SYSTEM dialogue into authored content: seven repeatable Topics and three system-initiated Scenes, retaining the original dialogue text, reply paths and conditional additions. The Topic and Scene requirements reference authored progression milestones and discoveries. Six missing progression milestones cover the first botnet node, first cloud server, first study, first training, first work and first successful crime; these milestones grant no capabilities and are driven by existing typed gameplay facts. The separate images.json catalog is declared in the content manifest, loaded with the narrative catalog and validated for stable IDs, alternative text and safe relative asset paths. The approved hero artwork is available at `Content/images/AI_agents_communicating.jpg`; M8.4.5 registers it through the separate `images.json` catalog and loads it into the SYSTEM channel without embedding asset metadata in dialogue content.

M8.4.5 presentation and interaction is complete. The SYSTEM page reuses the existing `MatrixRainSurface`; its glyph colour follows the active `AccentBrush` in Light and Dark themes, with restrained opacity behind the content. The conversation reading column is constrained to 640px and centred, and the supplied hero artwork retains its original colours with an act/status overlay. The shell owns temporary full-window navigation shared by SYSTEM and Editor: the exact originating page instance is retained and restored on Back/Escape, while abandoned destinations dispose transient origins correctly. Escape from a conversation abandons the uncommitted path and returns to the entry list; Escape from the entry list returns to the originating shell page. Conversation requests use monotonically increasing request IDs and capture their reply paths so stale asynchronous responses cannot replace a newer selection or complete it with the wrong choices. Dispatcher callbacks execute inline when already on the UI thread and marshal only when necessary, avoiding a WPF dispatcher deadlock. Tests cover overlapping queries, completion, replay, abandonment, selection and navigation lifecycle. The user has play-tested all seven Topics and three Scenes and confirmed that they work.

**Related documents:** `NARRATIVE.md` (story, tone and legacy narrative reference), `DECISIONS.md` (active architecture decisions), `IMPLEMENTATION_PLAN.md` (milestone sequencing), `LEGACY_GAP_ANALYSIS.md` (master/Version0_8 comparison), and the current persistence and content documentation.

This document is the M8 specification. It describes the intended new implementation, not a requirement to reproduce the legacy class structure or console presentation. Where the legacy implementation is used as a behavioural reference, that is stated explicitly.

---

## 1. Purpose

M8 implements the runtime that connects meaningful gameplay outcomes to player progression and narrative experience.

It delivers:

- A typed, deterministic fact pipeline for meaningful gameplay occurrences.
- Authored milestones, systems, capabilities and program grants.
- Runtime condition evaluation and capability enforcement.
- Authored narrative events and optional file-based discoveries.
- Host-neutral narrative delivery with acknowledgement, persistence and retry.
- Graph-based SYSTEM dialogue, including player-initiated topics and system-initiated scenes.
- A journal/tutorial guide derived from progression and available gameplay.
- Durable progression and narrative state, including save/load and prestige semantics.
- WPF presentation for narrative notifications, dialogue and journal content.

The implementation must preserve established gameplay behaviour from `Version0_8` where that behaviour remains relevant, while using the current application's architecture and typed command/query boundaries.

## 2. Goals and non-goals

### 2.1 Goals

1. Make facts the shared input to progression and narrative processing.
2. Keep gameplay code independent of authored milestone IDs, narrative IDs and story text.
3. Make progression and narrative content data-driven, validated and versioned.
4. Enforce capabilities consistently across terminal commands, WPF actions and ScriptApi calls.
5. Preserve one-time progression, discovery and dialogue semantics across save/load.
6. Make narrative delivery deterministic, host-neutral and resilient to interruption.
7. Preserve player agency: optional discoveries and dialogue must not become mandatory gameplay gates.
8. Keep all mutable game-state changes on the Core game owner thread.
9. Keep Core and Domain independent of Content, Infrastructure and Presentation.
10. Provide automated regression coverage for legacy gameplay behaviour and the new architecture.

### 2.2 Non-goals

M8 does not introduce:

- A generic quest engine, arbitrary content scripting, universal event bus or generic graph framework.
- A durable event-sourcing log of every gameplay fact.
- Narrative-driven morality, alignment, reputation or multiple-ending mechanics.
- Dialogue choices that directly alter gameplay, unless a later separately approved design explicitly introduces such mechanics.
- A new narrative database or a second persistence system.
- New story acts or narrative content that imply gameplay systems not yet implemented.
- A content editor; authoring-tool support belongs to M10.
- A migration/importer for legacy save files unless separately approved. Current save-version migrations remain mandatory.
- A new scripting language or a bypass around the existing ScriptApi and actor-policy pipeline.

## 3. Existing implementation and starting point

M8 must extend the current implementation rather than create a parallel runtime.

### 3.1 Existing foundations on master

The following foundations are implemented and form the M8 runtime baseline:

| Area | Existing implementation | M8 treatment |
|---|---|---|
| Facts | `NullByte.Domain/Facts/*` and typed gameplay fact producers | Typed vocabulary and producers cover the implemented network, server, filesystem, script, botnet, cloud and activity outcomes. |
| Fact processing | `IFactsProcessor`, `CompositeFactsProcessor`, progression and narrative processors | Composed in production `GameFactory`; ordered processing remains on the game owner thread. |
| Fact buffering | `TickBuffer`, command and operation contexts | Ordered buffering and tick integration are implemented. |
| Progression content | `Content/progression.json`, Content models and `ProgramCatalogProvider` | Authored capabilities, milestones, grants, program grants and purchase conditions are loaded and validated. |
| Conditions | `NullByte.Core/Conditions/*` and Content validation | Shared typed condition evaluation and context validation are implemented. |
| Progression runtime | `GameProgressionState`, `CapabilityAvailability`, `ProgressionFactsProcessor` | Tutorial/Freeplay state, milestone completion and derived capabilities are implemented. |
| Capability enforcement | `CapabilityActorPolicy`, terminal command descriptors, ScriptApi adapter | Terminal, typed WPF actions and ScriptApi actions/queries are protected by capability requirements. |
| Persistence | `GameSaveSnapshot`, snapshot factory, restore pipeline and versioned Infrastructure serialization | Current save format persists run progression and narrative state. Production registration of chained content-version migrations remains outstanding. |

### 3.2 Legacy behavioural reference

The `Version0_8` branch is the reference for established behaviour, not the architecture to copy wholesale. Relevant legacy areas include:

- `NullByte.Core/Narrative/NarrativeCoordinator.cs`
- `NullByte.Core/Narrative/NarrativeContentCatalog.cs`
- `NullByte.Core/Narrative/NarrativeContentLoader.cs`
- `NullByte.Core/Domain/NarrativeState.cs`
- `NullByte.Core/Narrative/Dialogue/*`
- `NullByte.Content/narrative/events.json`
- `NullByte.Content/narrative/discoveries.json`
- Legacy narrative, dialogue, progression and persistence tests.

Behaviour to preserve includes one-time milestone completion, Tutorial/Freeplay semantics, optional discoveries, SYSTEM topics/scenes, completed dialogue replay, choice-dependent dialogue additions, capability-filtered command availability and script capability enforcement.

The legacy coordinator, console renderer, terminal command classes, state containers and persistence DTOs are not to be ported as a unit.

### 3.3 Known current gaps

**M8.1 content-version migration policy — deferred until an authored content upgrade requires a transformation:** `GameSaveRestorer` accepts `IGameSaveMigration` implementations and applies them as a chain keyed by `(ContentId, FromVersion)`. The production WPF composition currently supplies an empty migration collection because the active `nullbyte.default` content remains at its initial version and no state transformation is required. This is intentional: do not register a no-op migration merely to make version mismatches load. The restorer already rejects duplicate source-version registrations and has regression coverage for multi-step upgrades, content-ID isolation, missing paths and cycles. When an authored content change requires a compatibility transformation, add a deterministic, narrowly scoped migration for that content ID and source/target version, register it in production composition, and test that registration and the required upgrade path. If no valid chain exists, restore must continue to fail with the existing content-identity mismatch. This is separate from Infrastructure save-format migrations (currently v12), which transform serialized DTO shape and are registered through the serializer's versioned migration pipeline.
- The Core journal-guide query and capability-filtered immutable projection are implemented, including granting-milestone name and path order per entry; the WPF journal page (Briefing Path, DECISIONS ## 52) and remaining terminal integration are complete under M8.5.
- The capability model intentionally covers authored, implemented gameplay. A future gameplay system must add its capability definitions, unlock grants and command/query mappings before it is exposed in Tutorial mode.
- Prestige installation is not a typed gameplay command; its WPF entry point therefore checks `prestige.install` directly before invoking the save/session coordinator.

## 4. Design principles

- **Code publishes facts; content decides what they mean.** Gameplay code reports resolved outcomes. Authored content maps those outcomes to progression and narrative consequences.
- **Facts are occurrences, not state.** They are transient inputs to consequence processing, not a durable event log.
- **Progression and narrative are separate consumers.** They may react to the same fact, but neither owns the other's state.
- **Conditions describe state.** A condition asks whether current durable state satisfies a requirement; it is not itself an event.
- **Capabilities describe permissions.** They are derived from game mode, progression and owned program grants.
- **Content is authoritative.** No embedded default narrative event or fallback story text is allowed.
- **Validate before runtime.** Invalid references, unsupported condition contexts or malformed dialogue graphs fail content loading.
- **One mutable-state owner.** Processing and state mutation occur synchronously on the game owner thread.
- **Presentation is an adapter.** It displays and acknowledges delivery items; it does not evaluate facts, conditions or progression.
- **Prefer focused components.** Do not recreate a monolithic `NarrativeCoordinator` that owns progression, discovery, dialogue and presentation.
- **Derived views over duplicate state.** Effective capabilities, capability maps, command guidance and journal entries are read models, not additional sources of truth.

## 5. Facts and consequence processing

### 5.1 Fact contract

A fact is an immutable, typed description of a meaningful gameplay occurrence. Every fact exposes a stable code-owned ID. Concrete facts expose only the typed payload needed for content matching and narrative placeholders.

Do not introduce an unrestricted `Raise(string, Dictionary<string, object>)` mechanism. Fact IDs and payload schemas are declared in code; content references those IDs and validated payload fields.

### 5.2 Fact emission rules

- Publish a fact only after the corresponding gameplay outcome has been resolved and the authoritative state transition has been applied.
- A completed but unsuccessful attempt may publish an outcome fact when the distinction is meaningful (for example, a completed hack attempt with `Succeeded = false`). Content can filter on that outcome.
- A rejected, invalid, unstarted or cancelled operation does not publish a completion fact.
- Repeating a no-op action does not publish a success fact unless the fact explicitly describes that occurrence.
- A restored background activity does not count as a newly started activity.
- Fact publication must not make an otherwise successful gameplay command fail because a presentation observer failed.
- Facts from commands and simulation are processed in deterministic order on the game owner thread.

### 5.3 Initial fact vocabulary

The exact set is finalized during implementation inventory, but M8 must cover every existing legacy trigger that is still supported by current gameplay. At minimum, assess and provide typed facts for:

| Fact ID (proposed stable vocabulary) | Occurrence |
|---|---|
| `network.servers-discovered` | One or more previously unknown servers were discovered. |
| `network.server-analyzed` | A server analysis completed successfully. |
| `network.server-connected` | A connection to a server was established. |
| `server.root-access-gained` | Root access was newly acquired. |
| `server.backdoor-installed` | A backdoor was newly installed. |
| `server.hack-completed` | A hack attempt completed, with success/outcome payload. |
| `filesystem.file-created` | A player-visible non-directory file was created. |
| `filesystem.file-read` | A player-facing read of a registered discovery file succeeded. |
| `script.started` | A script process successfully started. |
| `botnet.node-purchased` | A botnet node was successfully purchased. |
| `cloud.server-purchased` | A cloud server was successfully purchased. |
| `activity.started` | A supported course, training or work activity successfully started. |
| `activity.crime-resolved` | A crime attempt completed, including its success outcome. |

Fact names are illustrative until checked against existing naming conventions. Once authored content references an ID, that ID becomes a compatibility contract. Do not emit facts for unsupported legacy gameplay or invent facts for UI-only actions.

Fact payloads should include stable identifiers and display values only where necessary. For example, a network discovery fact may carry the newly discovered hostnames; a file fact carries server identity and normalized path; an activity fact carries activity kind and definition ID. Payload values used in narrative templates must be declared in the fact schema.

### 5.4 Processing lifecycle

The runtime consequence pipeline must fit the existing tick/command lifecycle:

1. Command handlers and simulation append facts to the existing per-batch/per-tick buffer.
2. The game owner thread invokes the production `IFactsProcessor` with facts in deterministic order and the relevant tick context.
3. Progression processing matches fact-triggered milestones and records newly completed milestones.
4. Effective capabilities are evaluated from the updated state.
5. Narrative processing evaluates event eligibility, discovery-related consequences and newly eligible dialogue scenes.
6. Resulting host-neutral delivery items are staged in deterministic order.
7. The updated snapshot and consequence events are published using the existing runtime publication guarantees.

A milestone made complete by a fact in the current batch is visible to narrative condition evaluation in that same processing cycle. Avoid hidden asynchronous processing that can reorder consequences relative to the triggering command.

### 5.5 Failure and idempotency

Processing must be designed to avoid duplicate milestone completion or duplicate pending delivery creation. Stable IDs and explicit state checks provide idempotency. Unexpected processing exceptions must follow the existing game failure semantics; do not silently swallow state-processing failures. Presentation observer failures are isolated from game processing.

## 6. Progression model

### 6.1 State concepts

Keep the following concepts distinct:

- **Progression mode:** Tutorial or Freeplay.
- **Milestone completion:** stable IDs of one-time progression points completed in the current run.
- **Capability availability:** derived permissions to use gameplay features.
- **Program ownership:** durable ownership of purchasable tools, stored through the existing player/program state.
- **Systems:** authored groupings of related capabilities; not a separate unlock state.
- **Run identity:** identifies a progression run for run-scoped delivery IDs and prestige transitions.

Do not overload faction or augmentation state with tutorial progression.

### 6.2 Tutorial and Freeplay

Both modes are supported.

- A new game defaults to **Tutorial**.
- Tutorial mode starts with only the intended initial diagnostic capabilities and unlocks additional capabilities through authored progression.
- Freeplay grants all defined capabilities without maintaining an explicit list of every capability and does not emit tutorial milestone or tutorial narrative messages.
- Optional discoveries may still be recorded in Freeplay as permanent discovery history, but their tutorial messages are suppressed.
- The mode is durable and restored from saves.
- Existing saves created before M8 have no progression mode or narrative state. Their migration must preserve access to already-established gameplay by migrating them to Freeplay with empty M8 progression collections, following the legacy compatibility behaviour.
- Freeplay policy is kept outside the shared condition evaluator. Conditions evaluate state; mode policy determines effective capability availability and whether tutorial progression is active.

If an explicit Freeplay new-game option is exposed, it must be a deliberate host choice; it must not be inferred from unrelated settings.

### 6.3 Milestones

Milestones are authored, one-time progression points triggered by facts.

A milestone definition includes:

- Stable ID.
- Human-readable name/description for authoring and diagnostics.
- One or more fact triggers, including optional payload filters.
- Associated capability grants, if any.
- Optional association with an authored narrative event.
- Any explicitly supported ordering/dependency metadata.

Initially, milestones are fact-triggered. Do not add condition-triggered milestones in M8; this avoids dependency cycles and makes causality explicit.

A milestone is completed at most once per progression run. Duplicate facts or repeated processing cannot duplicate its effects. Failed outcomes only complete milestones when the authored trigger and payload filter explicitly allow them.

### 6.4 Capabilities

A capability represents an action or feature the player may use.

- Effective capabilities are derived from progression mode, completed milestones and usable owned-program grants.
- Do not persist a second manually maintained list of effective capabilities.
- Capability IDs are stable and case-sensitive according to the existing content ID convention.
- Systems group capabilities for help, diagnostics and future tooling; grouping has no gameplay effect.
- A capability can be granted by a milestone or by an owned/usable program according to authored definitions.
- Freeplay exposes all known capabilities without adding every ID to the saved state.
- The capability map is a derived read model, not an independent state store.

### 6.5 Programs

Programs remain owned tools, not capabilities themselves.

- Program ownership remains in the existing player state and save model.
- Authored program definitions declare capability grants and existing price/description metadata.
- Effective capability evaluation includes grants from owned and usable programs.
- Commands/mechanics check capability requirements rather than hard-coded program IDs.
- The M7 temporary `ProgramIds.*` gating is removed where it duplicates the capability model.
- Do not introduce installation/activation mechanics in M8; ownership is sufficient for the current model.

### 6.6 Journal and contextual guidance

The journal/tutorial guide is a derived view over progression and capability metadata.

- It explains currently available actions and the next useful steps.
- It does not own progression state or duplicate command definitions.
- Command guidance should be derived from the command registry and capability metadata where practical.
- Locked commands are not presented as available actions.
- Journal entries may include authored narrative context, but operational instructions remain distinct from SYSTEM's narrative voice.
- The journal must not imply a feature that is not implemented.

## 7. Shared condition model

### 7.1 Supported condition forms

Use the existing typed, composable Content condition model and extend it only as needed for M8. The initial vocabulary includes:

- Milestone completed.
- Program owned.
- Discovery read.
- Dialogue entry completed.
- A specific dialogue choice recorded.
- All/any/not composition.
- Threshold (at least N of a set), if required by existing authored dialogue/progression content.

The current `allOf`, `anyOf`, `not`, `capabilityAvailable` and `milestoneCompleted` forms are retained where appropriate. Capability availability should not be used to create cyclic capability-unlock dependencies; validation must reject cycles or unsupported contexts.

### 7.2 Evaluation

- Condition evaluation is a Core runtime concern over a read-only progression/narrative state view.
- Evaluation is deterministic and side-effect-free.
- Conditions describe current state; they do not subscribe to events.
- The evaluator must not depend on Presentation or Content runtime objects.
- Infrastructure maps Content condition definitions into Core-owned immutable runtime representations.

### 7.3 Context restrictions and validation

Not every condition is legal in every content context. Define explicit allowed subsets for:

- Capability unlock conditions.
- Milestone trigger filters (fact payload matching, not arbitrary state conditions).
- Narrative event eligibility.
- Discovery eligibility, if applicable.
- Dialogue entry availability.
- Dialogue additions.

Content validation checks:
- Referenced IDs exist.
- Condition forms are allowed in their context.
- Recursive composition is structurally valid and bounded.
- Capability dependencies are acyclic.
- Fact IDs and payload fields are known and type-compatible.
- Dialogue milestone/discovery/entry/node/reply references resolve.
- Duplicate IDs are rejected across the combined content set.

Do not silently skip invalid references or substitute default conditions.

## 8. Narrative event content

### 8.1 Authored files

Narrative event definitions and discoveries are separate authored files:

- `narrative/events.json`
- `narrative/discoveries.json`

They are referenced through the content manifest. There are no embedded default events or discoveries. A missing referenced file, invalid JSON or unresolved reference is a content-loading error.

The events file is the sole source of authored event text, act/category association, fact trigger and milestone association. The discoveries file is the source of discovery metadata, message and associated virtual-file body.

### 8.2 Event definition

A narrative event definition includes:

- Stable content ID.
- Act/category metadata for organization only.
- Fact ID and optional typed payload filters.
- Optional associated milestone ID.
- Authored message text.
- Optional template placeholders validated against the fact payload schema.
- Delivery classification (run-scoped or permanent) where needed.

An event is eligible only when its fact trigger matches and its mode/requirements permit it. An event associated with a milestone must be ordered after the milestone consequence it describes.

### 8.3 Message rendering

- Placeholder names are validated during content loading against the declared fact payload.
- Rendering uses an immutable payload/context and never mutates the authored definition.
- Missing or invalid placeholder values are a processing/content error, not a reason to publish partially rendered text.
- Formatting must be deterministic and culture-invariant where values are identifiers or technical values.
- Operational command guidance should not be embedded as a substitute for command registry data.

### 8.4 Legacy event parity

The initial content port should preserve the supported Version0_8 opening sequence and its trigger semantics, including initialization/status, network discovery/analysis/connection, root access, first hack, file/script creation and supported expansion/activity events. Do not copy narrative text blindly if it contradicts current gameplay terminology or implemented features; review it against current mechanics.

## 9. File-based discoveries

A discovery is an optional or required authored record associated with a virtual file.

Each discovery contains:

- Stable ID.
- Host/server reference and normalized virtual-file path.
- Optional/required classification as narrative metadata.
- Authored discovery message.
- File body seeded into the initial world through the normal VFS write path.

Rules:

1. Only a successful player-facing file read can record a discovery.
2. Editor previews, RAM analysis, internal file reads, content validation and VFS seeding do not count.
3. A matching discovery is recorded once.
4. The file remains readable after discovery.
5. Optional discoveries do not gate gameplay capabilities or mandatory progression.
6. Discovery history is permanent across prestige.
7. In Tutorial mode, an authored discovery message is queued once. In Freeplay, the discovery is recorded but tutorial narrative delivery is suppressed.
8. Path matching uses the VFS normalization/case rules; the catalog must not introduce a conflicting path convention.

The initial port should include the three Version0_8 optional archive discoveries unless content review finds a direct conflict with the current world.

## 10. SYSTEM dialogue

### 10.1 Model

Dialogue remains graph-based and host-neutral.

- An **entry** is either a player-initiated Topic or a system-initiated Scene.
- An entry has a stable ID, act/category, title, root node and requirements.
- A Scene has a pending notice; a Topic does not.
- A **node** contains SYSTEM text, optional player replies and conditional additions.
- A **reply** contains stable ID, player text and optional next-node ID.
- A reply without a next node, or a node without replies, ends the conversation.
- Additions append text when their conditions hold and are evaluated when the node is shown, including during replay.

### 10.2 Interaction rules

- Topics are available when their requirements hold and can be asked again.
- Scenes become pending when their requirements hold and remain pending until completed.
- Scene notices are queued once and do not interrupt gameplay or block commands.
- Pending scenes appear before topics in the dialogue entry list.
- Completed scenes can be replayed.
- Completed topics can be asked again.
- Choices are committed only when the conversation completes.
- Closing/cancelling an unfinished conversation records neither completion nor partial choices; a pending scene remains pending and restarts from its root next time.
- A replay reconstructs the conversation using authored content and previously committed choices.
- For a Topic, only the latest completed conversation's committed choices are retained; asking the Topic again replaces that Topic's previous committed choice set when the new conversation completes. An abandoned attempt leaves the previous completed choice set unchanged.
- Replaying a completed Scene reconstructs it using its original committed choices; replay does not replace the historical choice set or re-queue the Scene as pending.
- The UI distinguishes the latest completed Topic state from the historical fact that the Topic was previously completed; a full transcript archive is out of scope for M8.4.
- Choices are narrative only. They do not grant capabilities, change gameplay state, affect morality/alignment or punish the player.

### 10.3 Dialogue runtime boundary

The Core dialogue service exposes typed queries/commands or equivalent application contracts for:

- Listing available topics, pending scenes and completed/replayable entries.
- Starting an entry.
- Advancing through a node/reply.
- Completing an entry and committing choices.
- Abandoning an unfinished conversation.

The runtime must treat completion as an atomic transition: validate the entire submitted reply path and all referenced IDs before changing durable completion or choice state. Duplicate completion requests must be idempotent or rejected without changing the recorded result.

The service is independent of WPF controls and terminal rendering. Presentation does not mutate dialogue state directly.

### 10.4 Content validation

Reject:
- Duplicate entry, node or reply IDs in their defined scope.
- Missing root nodes or dangling reply targets.
- Unreachable nodes.
- Scenes without a pending notice.
- Topics with a pending notice.
- Conditions that refer to missing milestones, discoveries, entries, nodes or replies.
- Invalid additions or reply structures.

The catalog should validate all references at load time, not discover malformed graphs during play.


### M8.4 implementation audit — 2026-12-14

The initial audit was performed against `master` before M8.4 implementation, then a clean feature branch `feature/m8-dialogue-system` was created from `master`.

Already present:
- `Content/narrative/dialogue.json` exists but currently contains an empty `entries` collection.
- `NullByte.Content.Narrative` defines authored entry, node, reply and addition records.
- `NarrativeContentValidator` validates dialogue graph structure and references, including entry/reply references in dialogue conditions.
- `NarrativeCatalogProvider` loads and maps dialogue into immutable Core-owned catalog records.
- Core catalog types include Topics/Scenes, nodes, replies, additions and requirements.
- Dialogue-specific condition definition types exist for completed entries and recorded choices.
- The Presentation project has an existing Matrix rain renderer, but it is currently a startup-screen component, not a reusable SYSTEM-channel background.

Not present in the audited tree:
- A Core dialogue runtime/service with typed start, advance, abandon and complete operations/queries.
- Authoritative Domain dialogue history/state and the corresponding immutable game-view projection.
- Pending-scene eligibility scheduling and durable pending/completed state transitions.
- Snapshot/DTO capture and restore for completed dialogue entries and committed choices.
- Full-window, shell-level WPF SYSTEM channel navigation, entry list, conversation view, pending-query badge and dialogue-specific presentation models.

Persistence baseline:
- The current save format is **v10**.
- The existing ordered migration pipeline ends at v10; dialogue persistence therefore requires a new migration step (v10 to v11) when the durable dialogue fields are introduced.
- In-progress conversations and tentative choices remain transient and must not be persisted. Existing completed history and committed choices must be persisted.

This is an inventory, not an implementation. The audit found no need to replace the existing authored dialogue schema or catalog projection wholesale; the runtime and presentation layers are the main missing pieces. The current empty dialogue content means no initial topics/scenes have yet been authored.

## 11. Narrative delivery

### 11.1 Delivery item

Core produces presentation-neutral delivery items. An item includes:

- Stable delivery ID.
- Content/event ID.
- Rendered message/body and semantic kind (for example, SYSTEM event, discovery or scene notice).
- Ordering information sufficient to preserve causal/publish order.
- Scope (run-scoped or permanent) where relevant.

Do not persist narrative message bodies as a replayable transcript. Persist delivery identity and status; authored content remains the source of message text.

### 11.2 Queue ownership and ordering

- Core owns the pending delivery queue and its durable delivery state.
- Items are created on the game owner thread as part of consequence processing.
- The host reads pending items through an immutable query/read model.
- Presentation displays them only after the command output that caused them, preserving consequence order.
- A scene notice follows the milestone/event message that made the scene eligible.
- Presentation never runs progression or narrative evaluation.
- A slow or failing presentation observer cannot block the game owner thread.

### 11.3 Acknowledgement and retry

The approved delivery guarantee is **at-least-once across crashes**, with stable IDs for duplicate suppression.

- Presentation acknowledges an item through a typed command after it has accepted/presented the item.
- An item is not considered delivered merely because it became eligible or was placed in the queue.
- Pending items are persisted and retried after save/load.
- Acknowledged delivery IDs are persisted so acknowledged items are not repeated after restore.
- If the process crashes after display but before acknowledgement is saved, the item may be shown again. The stable ID allows the host to suppress duplicates where it retains a local acknowledgement checkpoint.
- The guarantee is not exactly-once visual display; that cannot be guaranteed across a crash boundary.
- Acknowledgement is host acceptance/presentation, not proof that the player read or understood the message.
- Retry must not regenerate a new delivery ID or change the item's content/order.
- A permanent discovery delivery is not re-created by prestige. Run-scoped tutorial messages may be eligible again in a new run according to their milestone/event triggers.

### 11.4 Failure handling

Expected presentation unavailability leaves items pending. Invalid content/template rendering is a content/runtime error surfaced through the existing diagnostics/failure path; it must not silently mark the item delivered. Observer failures are isolated according to the existing observable delivery guarantees.

## 12. Capability enforcement

Capability gating is gameplay enforcement, not merely tutorial presentation.

- Command definitions declare required capabilities in code-owned metadata (for example, command registry descriptors).
- Actor policy evaluates capability requirements against authoritative state on the game owner thread.
- Terminal command resolution, help and completion hide locked commands; a guessed locked command behaves like an unknown command.
- WPF actions and other player-facing command paths use the same enforcement contract.
- ScriptApi methods that perform gated gameplay actions enforce the same capabilities; scripts cannot bypass tutorial restrictions.
- Trusted internal/system operations remain usable by trusted game code and do not require player capabilities unless explicitly defined.
- Capability checks are not duplicated as hard-coded branches inside gameplay handlers.
- Program ownership is not used as a substitute for capability checks.
- Freeplay exposes all defined capabilities.
- Actor-kind restrictions already handled by `IActorPolicy` remain centralized and compose with capability requirements; do not introduce separate command-specific actor checks.

A capability requirement must be explicit and testable. Commands with no capability requirement remain available in Tutorial mode only when they are intentionally part of the initial experience or administrative/system surface.

## 13. Persistence, migration and prestige

### 13.1 Durable state

Extend the existing `GameSaveSnapshot` and restore pipeline. Persist the minimum authoritative state needed to reproduce progression/narrative behaviour:

- Progression mode.
- Current progression run identity.
- Completed milestone IDs for the current run.
- Durable discovery IDs.
- Completed dialogue entry IDs.
- Committed dialogue choices.
- Pending delivery items or equivalent durable payload/reference data.
- Acknowledged delivery IDs (including scope).
- Any additional authoritative state that cannot be derived from existing persisted player/program state.

Do not persist:
- Transient facts or fact buffers.
- Effective capability lists (derived).
- Condition evaluation caches (derived).
- Dialogue conversation currently in progress or uncommitted choices.
- Narrative message transcript bodies as a separate history.
- Presentation-only selection, scroll or window state.

Program ownership remains persisted in its existing field. Effective capabilities are recomputed from saved mode, milestones and program ownership.

### 13.2 Save/load

- Snapshot capture and restoration remain owned by the existing Core/Infrastructure persistence flow.
- Validate all persisted IDs against the loaded content where appropriate. Unknown or invalid references follow the existing explicit migration/validation policy; do not silently invent replacements.
- A restored Tutorial run resumes from its milestones, discoveries, dialogue history and delivery state.
- Pending deliveries are available again after restoration.
- A restored Freeplay save does not initialize Tutorial progression.
- Session replacement disposes old runtime subscriptions and starts with state reconstructed from the snapshot.

### 13.3 Save migrations

- Increment the current save format version when M8 durable fields are introduced.
- Provide deterministic, ordered migrations from every currently supported save version.
- Existing pre-M8 saves without narrative state migrate to Freeplay with empty M8 progression collections, preserving current unrestricted gameplay.
- Do not introduce a separate DTO for every save version; use the established current DTO plus ordered migration steps.
- Migration must preserve existing save data and must be covered by tests, including malformed/unknown IDs and missing optional collections.

### 13.4 Prestige

Prestige starts a new progression run; it does not erase the player's permanent narrative history.

Run-scoped state resets according to existing prestige gameplay semantics:
- Current-run completed milestones.
- Run-scoped progression unlocks that are not retained by existing game rules.
- Run-scoped pending/acknowledged tutorial event deliveries.
- Current run identity is replaced.

Permanent narrative history survives:
- Discovered file records.
- Completed dialogue entries.
- Committed dialogue choices.
- Permanent discovery delivery identities/acknowledgements.

Program ownership and other gameplay state continue to follow the existing prestige carry-over rules; M8 must not redefine those rules. The mode (Tutorial or Freeplay) is retained unless the existing prestige contract explicitly says otherwise. New run milestone/event deliveries use run-qualified stable IDs so a new run can legitimately present its own tutorial milestones without colliding with acknowledged messages from a previous run. Permanent discovery IDs remain independent of run identity.

## 14. Content loading, versioning and mapping

- Content definitions live in `NullByte.Content`.
- Core-owned immutable runtime representations live in Core.
- Infrastructure discovers files through the content manifest, deserializes and validates Content definitions, and maps them to Core runtime types.
- Core and Domain must not reference the Content assembly.
- Content format versioning is separate from save-game versioning.
- Content schema changes use explicit deterministic ordered migrations from supported older content versions.
- Stable IDs are preserved wherever possible. Intentional ID changes require explicit mappings for persisted references.
- Missing referenced narrative files are load errors; do not fall back to embedded defaults.
- Validation errors include file/path and definition context suitable for diagnostics.
- Content load is all-or-nothing for the runtime catalog; do not run with a partially loaded progression/narrative catalog.

The initial authored layout follows the existing design direction:

```text
Content/
  progression.json
  narrative/
    events.json
    discoveries.json
    dialogue.json
```

The exact split of progression files may follow the current content model; do not split files solely for aesthetic reasons. The combined validated content set must enforce stable ID uniqueness and cross-reference integrity.

## 15. Architecture and project responsibilities

| Project/layer | Responsibilities | Must not own |
|---|---|---|
| Domain | Durable progression/narrative state primitives and domain invariants; typed fact contracts where they describe domain occurrences. | Content definitions, JSON, UI, file loading, narrative presentation. |
| Core | Fact buffering/processing orchestration, runtime condition evaluation, progression and narrative services, capability read models/enforcement contracts, dialogue state transitions, delivery queue and typed commands/queries. | Content assembly, JSON/file I/O, WPF controls, authored story text. |
| Content | Strongly typed authored definitions, condition AST, dialogue/event/discovery schemas and validators. | Live game state, runtime processing, persistence or Presentation. |
| Infrastructure | Content file discovery/deserialization/migrations/mapping; save serialization/migrations. | Gameplay rules or narrative decisions. |
| ScriptApi/Scripting | Expose existing gameplay operations through the same command/query and capability enforcement pipeline. | Direct access to Domain state or bypasses around Core policy. |
| Presentation | WPF notifications, SYSTEM dialogue experience, journal, pending-delivery display and acknowledgement commands. | Fact/condition evaluation, progression mutation or direct Domain/VFS access. |

### 15.1 Composition

The production `GameFactory` must compose the concrete facts/progression/narrative processing implementation and the required catalogs. Missing mandatory content providers must fail composition/load with actionable diagnostics rather than silently disabling M8.

Optional integrations must be explicit and must not silently disable progression or narrative in a production game.

### 15.2 Threading and publication

- All mutable state transitions occur on the game owner thread.
- Processing is synchronous and deterministic.
- Queries expose immutable snapshots/DTOs.
- Presentation receives events/delivery items asynchronously through existing host boundaries.
- No WPF dispatcher or control is referenced from Core.
- No presentation observer callback is executed synchronously on the game owner thread.

## 16. WPF experience

M8 includes player-facing presentation, but does not reproduce the legacy console layout.

### 16.1 Narrative notifications

- Narrative messages are presented in the existing game UI using the SYSTEM/narrative visual language.
- Command output appears before the narrative messages caused by that command.
- Notifications preserve order and can be acknowledged by the host after presentation.
- Pending deliveries are not silently discarded when the player navigates between pages.
- A notification must not steal focus or interrupt a timed gameplay operation.

### 16.2 SYSTEM dialogue

- Provide a dedicated WPF dialogue experience for Topics and pending/finished Scenes.
- Pending Scenes are visually distinguished and listed before Topics.
- Completed entries can be replayed.
- Dialogue is navigable by keyboard and pointer and can be closed without committing an unfinished conversation.
- The view consumes Core query/command contracts; it does not own dialogue rules.
- Dialogue additions and previously selected replies are reflected when replaying.
- Use Concept C as the visual baseline: a dedicated, full-window shell-level SYSTEM page rather than a workspace-embedded view, modal dialogue window or terminal transcript. It replaces the current shell page for the duration of the interaction and provides a clear return to the originating shell page. The channel uses a centred, approximately 640px reading column, restrained green SYSTEM typography, a subtle Matrix-rain environment, and a distinct entry-list and conversation presentation.
- The entry list separates pending queries/scenes, topics and completed/replayable conversations. Pending scenes appear first and carry a visible pending indicator; the terminal notification and channel badge must derive from the same authoritative pending-scene state.
- Opening and abandoning a pending scene does not acknowledge or consume it. It remains pending until the conversation completes.
- The conversation view is a restrained transcript, not a conventional chat UI: no speech bubbles or character avatars. SYSTEM messages, conditional additions and player replies have distinct but consistent visual treatments. Replies remain accessible above the footer. Authored attachments may be displayed as presentation cards.
- Escape while inside a conversation abandons it and returns to the entry list without committing choices. Escape from the entry list returns to the shell page that opened SYSTEM. The UI must clearly communicate the abandon behaviour; navigation controls must not silently discard an unfinished conversation.
- Use Consolas for SYSTEM dialogue typography, with the agreed 15px font size and 24px line height. The hero image retains its original blue/orange palette in both themes; verify contrast and readability in Light theme.
- Keep the image catalog in a separate authored `images.json` file rather than embedding image metadata in `dialogue.json`. Register and use the supplied hero image at `Content/images/AI_agents_communicating.jpg`; preserve its original blue/orange palette in both themes.
- Matrix rain should be reusable independently of the startup view and theme-aware where appropriate. Keep its movement subtle and avoid sound or visual intensity that competes with reading. Reduced-motion handling is not an M8.4.5 requirement.

### 16.3 Journal

- Provide a player-facing journal/tutorial guide surface.
- The journal reflects current capabilities and implemented gameplay commands/actions.
- It distinguishes operational guidance from narrative records.
- Optional discoveries can be browsed as history without being required to complete the tutorial.
- It must not reveal unavailable features as actionable instructions.

Detailed visual layout, animation and styling should follow existing WPF conventions and theme resources; this specification defines behaviour and boundaries rather than a pixel-level mockup.

## 17. Testing strategy

Tests belong at the owning layer and follow existing project conventions, including the `Infrastructure` test fixture pattern and `MethodName_StateUnderTest_ExpectedBehavior` naming.

### 17.1 Domain tests

- Progression mode and state invariants.
- Milestone completion idempotency.
- Effective capability derivation inputs.
- Durable/permanent state classification and prestige reset behaviour.
- Dialogue completion/choice state invariants.

### 17.2 Content tests

- Deserialization and validation of progression, event, discovery and dialogue definitions.
- Duplicate IDs and invalid references.
- Fact ID/payload schema compatibility.
- Condition context restrictions and invalid/cyclic capability dependencies.
- Dialogue graph reachability, roots, replies, additions and condition references.
- Missing required files and manifest references.
- Content format migration determinism.

### 17.3 Core tests

- Fact emission for successful, unsuccessful-completed, rejected, cancelled and no-op outcomes.
- Deterministic fact processing order across commands and simulation ticks.
- Progression milestone matching, payload filters and idempotency.
- Capability derivation from Tutorial, Freeplay, milestones and owned programs.
- Same-cycle milestone-to-narrative eligibility ordering.
- Narrative event placeholder rendering and invalid-template failure.
- Discovery only from successful player-facing file reads; editor/internal reads do not count.
- Delivery queue ordering, acknowledgement, retry, stable IDs and observer isolation.
- Dialogue topics/scenes, pending notices, cancellation, completion, replay and committed choices.
- Capability enforcement across terminal, UI and ScriptApi entry points.
- Session replacement and subscription disposal.

### 17.4 Infrastructure and persistence tests

- Content provider mapping from Content definitions to Core catalogs.
- Missing/invalid content failure.
- Save capture and restore of all durable M8 state.
- Every supported save migration into the M8 format.
- Pre-M8 save migration to Freeplay.
- Pending delivery retry and acknowledged delivery suppression after restore.
- Prestige save state reset/preservation boundaries.
- Deterministic serialization and rejection of invalid persisted references.

### 17.5 Presentation tests

- Narrative notification ordering and acknowledgement.
- Navigation does not lose pending deliveries.
- Dialogue view uses typed contracts and abandons incomplete conversations safely.
- Journal content reflects capability/read-model changes.
- No presentation callback is required to execute on the game owner thread.

### 17.6 Regression reference suite

Port or re-express relevant Version0_8 behavioural tests rather than copying legacy test infrastructure. At minimum cover:
- NarrativeCoordinator trigger parity.
- Discovery catalog and successful file-read behaviour.
- Dialogue catalog validation and service semantics.
- Progression persistence and Freeplay/Tutorial migration.
- Capability enforcement including ScriptApi bypass prevention.

## 18. Implementation plan

Implementation is divided into independently reviewable slices. Each slice must leave the branch buildable and tests green.

### M8.1 — Fact vocabulary and content integration

- Inventory current gameplay outcomes and legacy trigger coverage.
- Add typed fact records and emit them at authoritative completion points.
- Complete content definitions for progression, events, discoveries and dialogue.
- Add content validation, manifest references and deterministic versioned content migrations.
- Implement concrete `IGameSaveMigration` steps only when a content-version change requires a save-data transformation, and register those steps in production WPF composition when available.
- Verify migration registration and chained upgrades against the active manifest content identity; preserve fail-closed behaviour when a required migration is missing.
- Map validated Content definitions into Core-owned immutable catalogs.
- Compose providers and catalogs in the production factory.

**Exit criteria:** facts are emitted with correct semantics; content loads/validates/maps; production registers every required content-version migration and rejects unsupported version transitions; no Core/Domain dependency on Content.

### M8.2 — Progression runtime and capability enforcement

- Add Tutorial/Freeplay progression state and run identity.
- Implement condition evaluation and fact-triggered milestone processing.
- Derive effective capabilities from mode, milestones and program ownership.
- Declare command capability requirements and integrate with actor policy.
- Replace temporary program-ID checks.
- Filter help, command resolution and completion.
- Apply the same restrictions to WPF and ScriptApi entry points.
- Implement the capability-derived journal read model.

**Exit criteria:** progression is deterministic and idempotent; all player-facing paths enforce capabilities consistently; Freeplay remains unrestricted.

### M8.3 — Narrative events, discoveries and delivery

- Implement narrative event processing over typed facts.
- Implement placeholder validation/rendering.
- Seed authored discovery files through the VFS.
- Record discoveries only on successful player-facing reads.
- Add presentation-neutral delivery items, durable queue state, acknowledgement and retry.
- Preserve command-output-before-narrative ordering.

**Exit criteria:** legacy supported event/discovery behaviour is covered; deliveries survive save/load and are not lost on presentation interruption.

### M8.4 — Dialogue runtime

- Reuse and complete the existing dialogue catalog/content validation foundations rather than replacing them.
- Implement Core/Domain dialogue state transitions, typed queries/commands, Topics, Scenes, pending notices, graph traversal, conditional additions and replay.
- Evaluate Scene requirements after progression processing on every publication pass, including empty-fact passes; queue each eligible Scene once and keep it pending until successful completion.
- Project pending Scene IDs and authored notices from the same Domain state used by the SYSTEM channel; terminal notices are presentation-only and do not acknowledge or consume a Scene.
- Implement atomic completion and the agreed Topic-versus-Scene replay/choice retention rules.
- Persist completed entries and committed choices; do not persist an in-progress conversation or tentative choices.
- Persist completed dialogue entries, committed reply paths and pending Scene IDs in the current save DTO; migrate v10 saves to v11 with empty dialogue history while preserving existing save data.
- Serialize the M8.3 pending and acknowledged narrative-delivery queue in v11, closing the existing gap between Core snapshot capture and JSON persistence.
- Validate restored dialogue entry IDs, pending Scene kinds and committed reply paths against the loaded narrative catalog; preserve completed dialogue and permanent narrative delivery state through prestige while clearing run-scoped pending state.
- Author the initial dialogue entries and a separate `images.json` catalog.
- Implement the full-window, shell-level Concept C SYSTEM channel UI, including entry list, conversation presentation, pending indicator and the supplied hero image. Extract the Matrix-rain renderer for reuse and make its presentation theme-aware; keep the effect subtle.

**Exit criteria:** dialogue behaviour matches the specified legacy semantics without a console-specific runtime.

### M8.5 — Journal and remaining WPF integration

- Implement the journal/tutorial guide surface and its capability-derived read model.
- Complete remaining WPF integration outside the SYSTEM channel, including notification presentation and acknowledgement where not already covered by M8.3/M8.4.
- Verify navigation, keyboard/pointer interaction, theme consistency and no interruption of gameplay.

**Exit criteria:** the journal and remaining player-facing M8 integrations are accessible and operate only through Core contracts. The SYSTEM channel is delivered and validated under M8.4.5.

### M8.6 — Persistence, prestige and hardening

- Advance the current serializer through ordered migrations. The pre-M8 v9→v10 migration already defaults missing progression to Freeplay; add v11→v12 to grant `tutorial.expansion.first-backdoor` when an older Tutorial save already contains a backdoor, without adding Tutorial state to Freeplay.
- Require a persisted, non-empty progression run ID when writing current-format saves; retain the legacy null-ID path only while restoring saves that predate progression identity.
- Preserve the active Tutorial/Freeplay mode through prestige, create a fresh run identity, clear completed run milestones and pending Scenes, and retain only the agreed permanent state.
- Validate unique pending-delivery sequence numbers at serialization and restoration, restore pending items in sequence order, and verify at-least-once delivery across save/load and interruption boundaries.
- Complete any remaining edge cases found in the final M8 acceptance review and run the final end-to-end, architecture and regression validation.
- Update `NARRATIVE.md`, `IMPLEMENTATION_PLAN.md`, `DECISIONS.md` and other affected documentation; do not manually update the generated `wiki` directory.

**Exit criteria:** save/load/prestige preserve the defined state boundaries; pre-M8 saves remain unrestricted; delivery recovery is ordered and at-least-once; all CI checks pass; documentation reflects implemented behaviour.

## 19. Acceptance criteria

M8 is complete when all of the following hold:

1. Every supported legacy progression/narrative trigger has an explicit typed fact or documented intentional removal.
2. Facts are emitted only for resolved outcomes and are processed deterministically on the game owner thread.
3. Progression definitions are authored, validated and mapped without Core/Domain referencing Content.
4. Tutorial starts with intended initial capabilities; milestones unlock the expected capabilities exactly once.
5. Freeplay is unrestricted and emits no tutorial progression messages.
6. Programs grant capabilities through authored definitions; temporary hard-coded program-ID gates are removed.
7. Terminal, WPF and ScriptApi player-facing operations enforce the same capability requirements.
8. Locked terminal commands are hidden from help/completion and behave as unknown commands when guessed.
9. Narrative event text and discoveries are authored; missing referenced files fail content loading.
10. File discoveries are recorded only through successful player-facing reads and remain optional unless explicitly authored otherwise.
11. Narrative delivery is ordered, acknowledged, persisted and retried at-least-once across crashes with stable IDs.
12. Dialogue supports Topics, pending Scenes, graph traversal, conditional additions, safe cancellation, completion and replay.
13. Dialogue choices are narrative-only and committed only when a conversation completes.
14. Journal guidance is derived from capabilities and implemented command/action metadata.
15. Save/load restores Tutorial/Freeplay state, milestones, discoveries, dialogue history and delivery state.
16. Pre-M8 saves migrate to Freeplay without losing existing gameplay state.
17. Prestige resets run-scoped progression while preserving permanent discovery and dialogue history.
18. WPF presents notifications, dialogue and journal without containing gameplay or narrative rules.
19. Relevant Version0_8 behaviour is covered by new tests.
20. Build, tests, formatting, static analysis and architecture tests pass.

## 20. Open decisions and implementation notes

The following decisions are settled for M8:

| Topic | Decision |
|---|---|
| Scope | Complete progression, facts and narrative runtime, including player-facing WPF experience. |
| Legacy reference | Preserve gameplay behaviour where appropriate; improve design rather than porting legacy architecture. |
| Tutorial/Freeplay | Both supported; new games default to Tutorial; pre-M8 saves migrate to Freeplay. |
| Delivery | Core-owned durable queue; typed acknowledgement; at-least-once retry across crashes; stable IDs; no exactly-once display claim. |
| Prestige | Reset run-scoped progression; preserve permanent discoveries, completed dialogue and historical choices. |
| Persistence | Extend current DTO and ordered migration pipeline; no DTO-per-save-version. |
| Content | Authored events/discoveries/dialogue; no embedded default narrative content. |
| Presentation | WPF-native experience, not a port of the legacy console renderer. M8.4.5 delivers the full-window, shell-level Concept C SYSTEM channel. |
| Dialogue UI | Full-window shell-level page; centred ~640px reading column; restrained transcript without chat bubbles/avatars; Consolas 15px/24px; supplied `Content/images/AI_agents_communicating.jpg` retained in its blue/orange palette in both themes and registered through separate `images.json`; subtle reusable Matrix rain. |
| Dialogue replay | Topics retain only the latest completed choice set; a new completed run replaces it. Completed Scenes replay with their original choices and are not re-pended. Abandoned attempts do not change committed history. |
| Dialogue cancellation | Escape abandons an unfinished conversation back to the entry list; Escape from the list returns to the originating shell page. A pending Scene remains pending until completed. |
| Dialogue completion | Validate the full path before mutation; completion is atomic and duplicate completion cannot alter recorded choices. |
| Repository workflow | Feature branch; no PR or merge until explicitly agreed. |

The implementation must verify exact fact coverage, current save-version migration entry points, prestige reconstruction flow and command/API registration points before changing them. If investigation reveals a conflict with this specification, document the conflict and request a decision rather than silently changing the agreed behaviour.

---

## Appendix A — Initial legacy parity checklist

This checklist is a behavioural inventory, not a requirement to preserve obsolete console-specific interactions.

- [ ] Initialization and status tutorial milestones.
- [ ] First network scan, analysis and connection.
- [ ] First root access and successful hack.
- [ ] First file creation and first script.
- [ ] First botnet node and first cloud server.
- [ ] First backdoor.
- [ ] First supported study/training/work activity and successful crime.
- [ ] Optional archive discoveries and authored file bodies.
- [ ] SYSTEM Topics and Scenes from the supported Version0_8 content.
- [ ] Conditional dialogue additions and replay using committed choices.
- [ ] Capability-filtered help and command completion.
- [ ] ScriptApi capability enforcement.
- [ ] Freeplay suppression of tutorial progression messages.
- [ ] Save/load and prestige state semantics.
- [ ] Message delivery ordering and duplicate/retry behaviour.

## Appendix B — Known reference tests

Use these legacy test suites as behavioural references and re-express them in the current project test structure:

- `NarrativeCoordinatorTests`
- `NarrativeContentCatalogTests`
- `NarrativeContentLoaderTests`
- `NarrativeDiscoveryCatalogTests`
- `DialogueCatalogTests`
- `DialogueServiceTests`
- `ProgressionPersistenceTests`

Current master test areas to extend include:

- `NullByte.Core.Tests/GameRuntime/TimedHackCompletionTests.cs`
- `NullByte.Core.Tests/GameRuntime/GameSimulationLoopTests.cs`
- `NullByte.Core.Tests/GameRuntime/GameFactoryTests.cs`
- `NullByte.Domain.Tests/Progression/ProgressionStateTests.cs`
- `NullByte.Content.Tests/ProgressionContentValidatorTests.cs`
- `NullByte.Content.Tests/ConditionDefinitionValidatorTests.cs`
- `NullByte.Infrastructure.Tests/Content/ProgramCatalogProviderTests.cs`
