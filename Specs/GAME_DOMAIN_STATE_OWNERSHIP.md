# Game-Domain State Ownership and Core File Map

**Status:** Proposed — review before implementation  
**Scope:** Conceptual ownership of every current source file in `NullByte.Core`, based on the game-first vocabulary agreed on 23 December 2026. This is a mapping and refactoring plan, not authorization to begin the refactor.

## 1. Purpose

The current Core layout has improved: feature messages are grouped in `Gameplay/<Feature>/*Messages.cs`, read models are grouped in `Views/*Views.cs`, and runtime handlers are grouped in partial `GameEngine` files. The remaining difficulty is that some state containers still group data by convenient implementation ownership rather than by the game concern responsible for it.

This document makes the intended ownership explicit before proposing file moves or state extraction. It distinguishes:

- **Game domains:** concepts in the simulated world and gameplay.
- **Technical mechanisms:** runtime orchestration, event-rule execution, persistence, content loading and published views.
- **Current implementation location:** where a type lives today.
- **Target conceptual owner:** which domain should own its meaning and mutable state.
- **Disposition:** what should happen to the file when that boundary is addressed.

The existing `Specs/CORE_VOCABULARY.md` remains a separate architectural vocabulary for Chronicle, EventRules, Lifetime and Requirements. It describes technical/gameplay mechanisms and does not replace this game-domain model.

## 2. Agreed game-first vocabulary

| Domain | Concepts | Ownership rule |
|---|---|---|
| **World** | Network, Servers, Filesystems, Organizations, Infrastructure | Owns entities, systems and facts that exist independently of the player's knowledge of them. |
| **Player** | Identity, Location, Knowledge, Capabilities, Possessions | Owns player identity and player-specific relationships, not every value associated with the player. |
| **Actions** | Hacking, Network Operations, File Operations, Execution, Activities, Operations | Owns what actors do and the state of ongoing or timed actions. |
| **Economy** | Money, Value, Production, Transactions, Rewards, Costs | Owns economic value and its movement; it does not own every purchasable or consumable resource. |
| **Advancement** | Skills, Careers, Faction Standing, Unlocks, Research, Prestige | A category containing independent progression systems, not one shared state object. |
| **Narrative** | Story, Characters, Dialogue, Missions, Journal | Owns narrative context, objectives, choices and narrative consequences. |

### 2.1 Domain decisions that constrain the mapping

- **Server** is a computer with independently modelled subsystems. Its compute capacity, security/access, economic characteristics and storage are server characteristics. Network topology is owned by Network, not by an individual server.
- **Program** is a player-owned tool/capability. Distinguish the definition of a program, the player's ownership of it, its effects and its execution. Do not invent a process/execution-instance model until gameplay requires one.
- **Mission** combines narrative context, objectives and gameplay consequences. It is not synonymous with an event rule, activity or operation.
- **Organizations** such as Companies and Factions are World entities. Employment and membership are player relationships; career/rank and faction standing are Advancement; pay and rewards are Economy.
- **Discovery** is an underlying fact or event uncovered in the world. The player's Knowledge records what the player has learned about it. A discovered fact and the player's record of knowing it are distinct.
- **Resources** belong to their owning domain/entity: RAM to Server/Compute, storage to Filesystems, hardware to Player/possessions, money and economic value to Economy. Economy may price or exchange resources without owning them.

## 3. Ownership rules

These rules should guide future changes, even before files move.

1. **A state object owns facts and invariants in one domain.** It may refer to another domain by stable identity, but should not become the owner of the other domain's state.
2. **An entity owns its characteristics; relationship domains own relationships.** A Server owns its RAM capacity. Network owns the topology connecting servers. Player's employment is not a property of the Company definition.
3. **Actions own in-flight action state, not the lasting outcomes.** An Activity may accumulate a session's earnings/experience for reporting, but Economy owns the balance and Advancement owns the lasting skill progress.
4. **Definitions are not state.** Authored immutable content remains definitions/catalogs; mutable player/world state belongs to the domain state.
5. **EventRules are a mechanism, not the domain that owns every effect.** They can invoke Knowledge, Narrative, Advancement or other domain behaviour.
6. **Views are projections, not ownership.** A combined Player profile may display money, location and skills without making Player the owner of all three.
7. **Persistence mirrors ownership but does not dictate it.** Snapshot sections should eventually align with domain-owned state. A save-format change must preserve the existing validation/versioning rules and is a separate implementation concern.
8. **Do not create empty abstractions pre-emptively.** A domain can be named in the vocabulary before it needs its own class, project or folder.

## 4. Target domain map

The following is a conceptual target. It is not a mandatory one-folder-per-domain layout.

### World

- **Network:** topology, links, reachability and network-level discovery rules.
- **Server:** server identity and server-specific subsystems: compute, security/access and economic characteristics.
- **Filesystem:** directories, files and path semantics associated with a host.
- **Organization:** Company and Faction definitions/entities.
- **Infrastructure:** facilities and other world locations/resources, where these become more than authored references.

### Player

- **Identity and location:** home/current server and other player identity/location facts.
- **Knowledge:** player-known servers and recorded discoveries/known facts.
- **Capabilities:** owned Programs and installed Augmentations, where the state describes what the player can do.
- **Possessions:** owned Hardware and other player-held resources.

Skills do not belong to Player merely because they describe the player. Their progression state belongs to Advancement.

### Actions

- **Operations:** bounded, timed processes such as Hack, Grow, Weaken, Backdoor and Analyze.
- **Activities:** ongoing pursuits such as Study, Company Work, Faction Work and Crime.
- **Other action families:** hacking, file operations and execution may remain message/handler groupings until they need independent mutable state.

### Economy

- Player balances, server balances and other money accounts.
- Prices, costs, payments, rewards and transactions.
- Production and growth rules that change economic value.
- Economic messages and queries.

Economy does not own RAM, storage, hardware or programs; it owns the economic rules and values associated with them.

### Advancement

Keep independent state/rules for:
- Skills and experience.
- Careers and company rank progression.
- Faction standing, favor and advancement.
- Unlocks.
- Research, if introduced.
- Prestige and long-term retention rules.

Some of these may refer to World organizations or Player capabilities. They should not be combined into one generic AdvancementState.

### Narrative

- Narrative entries and journal history.
- Dialogue scenes, nodes, choices and completion.
- Missions, when implemented, coordinating narrative, objectives and gameplay consequences.

Discoveries are facts in the world and player knowledge records; Narrative may present them, but should not automatically own their canonical state.

## 5. Current file-by-file mapping

Disposition meanings:

- **Keep:** current location and responsibility are broadly sound.
- **Move:** responsibility is clear but the file is in the wrong feature/technical area.
- **Split:** one file/type currently owns concepts from multiple domains.
- **Combine:** multiple small files should be considered together only if they form one cohesive concern; not a default cleanup action.
- **Defer:** leave as-is until the domain is needed or a related refactor is justified.
- **Review:** likely sound, but confirm during the implementation design.

### 5.1 Content definitions

Content definitions are immutable authored data, not mutable domain state. Keep a technical Content layer for loading/catalog composition, but group definition types by domain as the content set grows. Do not move all definitions into runtime domain state folders merely to make the tree look symmetrical.

| Current file | Conceptual owner | Disposition and recommendation |
|---|---|---|
| `Content/GameContent.cs` | Content catalog/composition | **Split (later).** It currently aggregates and validates narrative, activities, organizations, hardware, programs and unlock content. Keep the aggregate as a composition root, but extract validation by content family when it becomes unwieldy. |
| `Content/NarrativeEntryDefinition.cs` | Narrative | **Keep.** |
| `Content/DialogueEntryDefinition.cs` | Narrative | **Keep.** |
| `Content/DialogueNodeDefinition.cs` | Narrative | **Keep.** |
| `Content/DialogueReplyDefinition.cs` | Narrative | **Keep.** |
| `Content/JournalGuideEntryDefinition.cs` | Narrative | **Keep.** |
| `Content/DiscoveryDefinition.cs` | World fact / Knowledge reference | **Review.** Definition is authored world content; keep distinct from the player's recorded knowledge. |
| `Content/UnlockDefinition.cs` | Advancement | **Keep.** |
| `Content/CompanyDefinition.cs` | World / Organizations | **Keep.** |
| `Content/CompanyRankDefinition.cs` | Advancement / Career, referencing a Company | **Review.** It is authored career progression content, not the Company entity itself. |
| `Content/FactionDefinition.cs` | World / Organizations | **Keep.** |
| `Content/CourseDefinition.cs` | Advancement / Skills | **Review.** |
| `Content/FacilityDefinition.cs` | World / Infrastructure | **Keep.** |
| `Content/CrimeDefinition.cs` | Actions / Crime activity content | **Keep.** |
| `Content/AugmentationDefinition.cs` | Player / Capabilities and Advancement | **Review.** Definition describes an enhancement; acquisition/install progression is separate state. |
| `Content/HardwareDefinition.cs` | Player / Possessions | **Keep.** |
| `Content/ProgramDefinition.cs` | Player / Capabilities | **Keep.** |
| `Content/Requirements.cs` | Shared gating mechanism | **Keep.** It is a cross-domain mechanism, not an Advancement-owned state type. |

### 5.2 Gameplay domain files

| Current file(s) | Target owner | Disposition and recommendation |
|---|---|---|
| `Gameplay/Network/NetworkState.cs` | World / Network | **Keep, then split if needed.** Own topology and network-level operations. Stop relying on per-server connection collections as the authoritative topology. |
| `Gameplay/Network/ServerState.cs` | World / Server | **Split (design first).** Retain Server identity and server-owned characteristics. Group compute, security/access and economic characteristics conceptually; do not make Network own these. |
| `Gameplay/Network/NetworkSnapshot.cs` | World / Network + Server snapshots | **Split/review.** Separate topology snapshot from server characteristics only if the resulting ownership is clearer. |
| `Gameplay/Network/ServerPort.cs` | World / Server security/access | **Move/review.** Keep with Server if it remains a server capability; Network is not its semantic owner. |
| `Gameplay/Network/NetworkMessages.cs` | World / Network and Server messages | **Split (later).** Keep network commands/queries/events together; place server-specific messages with Server when that feature has enough distinct messages. |
| `Gameplay/Files/FileSystemState.cs` | World / Filesystem | **Keep.** |
| `Gameplay/Files/FileSystemSnapshot.cs` | World / Filesystem | **Keep.** |
| `Gameplay/Files/VirtualPath.cs` | World / Filesystem | **Keep.** |
| `Gameplay/Files/FileMessages.cs` | World / Filesystem; player interaction | **Keep/review.** File mutations belong to Filesystem; current-directory commands may reference Player location. |
| `Gameplay/Player/PlayerState.cs` | Player identity/location only, with references to other domains | **Split (high priority).** Money, skill experience and discovered-server knowledge should move to Economy, Advancement and Knowledge respectively. Current directory should be reconsidered as player location within a Filesystem, rather than a filesystem-owned fact. |
| `Gameplay/Player/PlayerSnapshot.cs` | Player + other domain snapshots | **Split with state extraction.** The player snapshot should not remain the long-term container for money, skills and knowledge after their ownership moves. |
| `Gameplay/Player/PlayerMessages.cs` | Player profile/location and possibly knowledge | **Split/review.** Keep identity/location messages; place skill, money and knowledge messages with their domains. |
| `Gameplay/Programs/ProgramState.cs` | Player / Capabilities | **Keep.** Ownership of programs belongs to the player. |
| `Gameplay/Programs/ProgramSnapshot.cs` | Player / Capabilities | **Keep.** |
| `Gameplay/Programs/ProgramMessages.cs` | Player / Capabilities | **Keep.** |
| `Gameplay/Programs/ProgramRules.cs` | Player capability/acquisition rules; Economy input | **Keep/review.** It can evaluate purchase availability but must not own or mutate the money balance. |
| `Gameplay/Programs/ProgramEffect.cs` | Player capability effects / action integration | **Review.** Keep effects as definitions of what a program enables; avoid turning this into a general process model. |
| `Gameplay/Hardware/HardwareState.cs` | Player / Possessions | **Keep.** |
| `Gameplay/Hardware/HardwareSnapshot.cs` | Player / Possessions | **Keep.** |
| `Gameplay/Hardware/HardwareMessages.cs` | Player / Possessions | **Keep.** |
| `Gameplay/Hardware/HardwareRules.cs` | Player acquisition and availability | **Keep/review.** Price/funds are Economy inputs, not Hardware-owned state. |
| `Gameplay/Hardware/HardwareEffect.cs` | Player capability effects | **Keep.** |
| `Gameplay/Hardware/HardwareAvailability.cs` | Player acquisition view/policy | **Keep.** |
| `Gameplay/Hardware/HardwareOwnershipScope.cs` | Player possession lifetime | **Keep/review.** Lifetime is a cross-cutting retention characteristic, not an additional domain. |
| `Gameplay/Skills/SkillIds.cs` | Advancement / Skills | **Keep.** |
| `Gameplay/Skills/SkillRules.cs` | Advancement / Skills | **Keep.** |
| `Gameplay/BalanceConfig.cs` | Shared game balance configuration | **Keep.** Technical configuration shared by domains, not mutable Economy state. |
| `Gameplay/HackingFormulas.cs` | Actions / Hacking, with Advancement inputs | **Keep/review.** Deterministic calculations can remain a focused formula module. |
| `Gameplay/Activities/ActivityState.cs` | Actions / Activities | **Keep, then narrow.** It may retain current activity/session data and accumulated outcomes for that activity. It must not become the owner of lasting money, skill XP or organization standing. |
| `Gameplay/Activities/ActivitySnapshot.cs` | Actions / Activities | **Keep.** Snapshot only the activity's in-flight state and any session totals needed for correct resume/reporting. |
| `Gameplay/Activities/ActivityMessages.cs` | Actions / Activities | **Keep.** |
| `Gameplay/Activities/ActivityKind.cs` | Actions / Activities | **Keep.** |
| `Gameplay/Activities/ActivityMode.cs` | Actions / Activities | **Keep.** |
| `Gameplay/Activities/ActivityStopReason.cs` | Actions / Activities | **Keep.** |
| `Gameplay/Activities/ActivityFormulas.cs` | Actions / Activities | **Keep.** |
| `Gameplay/Operations/OperationsState.cs` | Actions / Operations | **Keep.** |
| `Gameplay/Operations/OperationState.cs` | Actions / Operations | **Keep.** |
| `Gameplay/Operations/OperationWaiter.cs` | Actions / Operations lifecycle | **Review.** It is an orchestration/helper concern; retain near Operations unless it is purely runtime scheduling. |
| `Gameplay/Operations/OperationMessages.cs` | Actions / Operations | **Keep.** |
| `Gameplay/Companies/CompanyRules.cs` | Advancement / Careers, referencing World Organizations | **Move/review.** Company eligibility, rank and promotion rules are career advancement, not Company entity behaviour. |
| `Gameplay/Companies/CompanySnapshot.cs` (contains `CompanyState`) | Advancement / Career relationship state | **Split.** Move `CompanyState` into `CompanyState.cs`; keep snapshot records/validation beside the state. State is employment, rank and standing, not the Company definition. |
| `Gameplay/Companies/CompanyMessages.cs` | Advancement / Careers and Economy rewards | **Review.** Group employment/career messages here; separate generic economic messages into Economy. |
| `Gameplay/Factions/FactionState.cs` | Advancement / Faction relationship state | **Move/review.** Invited/joined, reputation and favor are player-to-faction relationships and advancement. The Faction entity itself belongs to World. |
| `Gameplay/Factions/FactionSnapshot.cs` | Advancement / Faction relationship state | **Keep with state after domain placement.** |
| `Gameplay/Factions/FactionRules.cs` | Advancement / Faction standing/invitations | **Move/review.** Rules concern player advancement and eligibility, using World faction definitions. |
| `Gameplay/Factions/FactionFormulas.cs` | Advancement / Faction standing | **Keep with Advancement.** |
| `Gameplay/Factions/FactionMessages.cs` | Advancement / Faction relationship | **Keep/review.** |
| `Gameplay/Factions/FactionWorkKind.cs` | Actions / Faction Work | **Move/review.** This describes an activity/action mode rather than the faction entity or standing. |
| `Gameplay/Augmentations/AugmentationState.cs` | Player / installed capabilities and Advancement | **Keep/review.** Installed enhancements are player capability state; install count/retention is advancement/prestige-related. Avoid premature split unless independent rules emerge. |
| `Gameplay/Augmentations/AugmentationSnapshot.cs` | Player / installed capabilities | **Keep.** |
| `Gameplay/Augmentations/AugmentationMessages.cs` | Player acquisition/install and Advancement | **Review.** Separate prestige/install lifecycle messages from ordinary capability ownership only if needed. |
| `Gameplay/Augmentations/AugmentationFormulas.cs` | Player capability modifiers | **Keep.** |
| `Gameplay/Augmentations/AugmentationModifier.cs` | Player capability modifiers | **Keep.** |
| `Gameplay/Augmentations/AugmentationModifiers.cs` | Player capability modifiers | **Keep.** |
| `Gameplay/Augmentations/AugmentationAvailability.cs` | Player acquisition/Advancement eligibility | **Keep/review.** |
| `Gameplay/Economy/EconomyMessages.cs` | Economy | **Keep.** Add state/rules only when extraction is designed. |
| `Gameplay/Chronicle/ChronicleState.cs` | Narrative + Knowledge + Advancement + gameplay-rule history | **Split (high priority).** It currently owns narrative entries/dialogue, discoveries, unlocks and completed event rules. |
| `Gameplay/Chronicle/ChronicleSnapshot.cs` | Multiple domain snapshots | **Split with state extraction.** Eventually separate Narrative, Knowledge, Advancement and rule-history snapshot sections. |
| `Gameplay/Chronicle/NarrativeEntryState.cs` | Narrative / Journal | **Move.** |
| `Gameplay/Chronicle/DialogueSceneState.cs` | Narrative / Dialogue | **Move.** |
| `Gameplay/Chronicle/ChronicleMessages.cs` | Narrative, Knowledge and Advancement messages | **Split (later).** Place messages with their owning domain; retain only true chronicle/history queries if a Chronicle concept remains. |
| `Gameplay/Chronicle/PermanentChronicle.cs` | Multiple domains' permanent retention | **Split/review.** Permanent state should be captured by its owning domains; a coordinator may compose it but should not own their concepts. |
| `Gameplay/Chronicle/UnlockIds.cs` | Advancement / Unlocks | **Move.** |
| `Gameplay/Chronicle/PresentationUnlockIds.cs` | Presentation mapping for Advancement unlocks | **Move/review.** Prefer presentation-specific mapping outside Core gameplay state if it is purely UI gating. |
| `Gameplay/EventRules/EventRule.cs` | Cross-domain event-rule mechanism | **Keep.** |
| `Gameplay/EventRules/EventRules.cs` | Cross-domain event-rule definitions/catalog | **Keep.** |
| `Gameplay/EventRules/EventRuleMessages.cs` | Event-rule service/message contracts | **Keep.** |
| `Gameplay/EventRules/EventRuleService.cs` | Cross-domain event matching mechanism | **Keep.** |
| `Gameplay/EventRules/RuleEffect.cs` | Cross-domain effect mechanism | **Keep.** |
| `Gameplay/EventRules/RuleExecutor.cs` | Cross-domain orchestration of effects | **Keep/review.** It should delegate state changes to the owning domain APIs. |
| `Gameplay/EventRules/GrantUnlockEffect.cs` | Advancement / Unlocks effect | **Keep as effect record;** execution delegates to Advancement. |
| `Gameplay/EventRules/RecordDiscoveryEffect.cs` | Knowledge effect | **Keep as effect record;** execution delegates to Knowledge, not Chronicle. |
| `Gameplay/EventRules/LogEntryEffect.cs` | Narrative / Journal effect | **Keep as effect record;** execution delegates to Narrative. |
| `Gameplay/EventRules/QueueDialogueSceneEffect.cs` | Narrative / Dialogue effect | **Keep as effect record;** execution delegates to Narrative. |
| `Gameplay/EventRules/EvaluateFactionInvitationsEffect.cs` | Advancement / Faction relationship | **Keep as effect record;** execution delegates to Advancement. |
| `Gameplay/Requirements/RequirementRules.cs` | Shared gating mechanism | **Keep.** Pure/shared requirements are cross-domain, not state ownership. |
| `Gameplay/Lifetime.cs` | Cross-cutting retention characteristic | **Keep.** It describes lifetime, not a game domain. |
| `Gameplay/DeterministicRandom.cs` | Simulation infrastructure | **Keep/review.** Shared deterministic service used by gameplay rules. |

### 5.3 Runtime and composition files

Runtime coordinates domain behaviour; it should not become the owner of domain concepts. Handler files are grouped by message feature today, which is a useful implementation arrangement even when a feature spans more than one domain.

| Current file | Target responsibility | Disposition and recommendation |
|---|---|---|
| `Runtime/GameEngine.cs` | Runtime orchestration and command dispatch | **Keep.** Avoid putting domain policy or state ownership here. |
| `Runtime/GameEngine.Network.cs` | Network/Server handlers | **Keep/review.** Split handlers only if Network and Server messages become distinct feature groups. |
| `Runtime/GameEngine.Files.cs` | Filesystem handlers | **Keep.** |
| `Runtime/GameEngine.Player.cs` | Player identity/location/profile handlers | **Review.** Remove money/skills/knowledge queries from this grouping when their messages move. |
| `Runtime/GameEngine.Economy.cs` | Economy handlers | **Keep, then expand.** It currently mutates `Player.Money`; this is the natural handler entry point for the Economy extraction. |
| `Runtime/GameEngine.Skills.cs` | Advancement / Skills handlers | **Keep.** |
| `Runtime/GameEngine.Programs.cs` | Player / Capabilities handlers | **Keep.** Purchase path should call Economy for payment. |
| `Runtime/GameEngine.Hardware.cs` | Player / Possessions handlers | **Keep.** Purchase path should call Economy for payment. |
| `Runtime/GameEngine.Augmentations.cs` | Player capability and Advancement handlers | **Review.** Installation/prestige lifecycle may eventually be separated from acquisition. |
| `Runtime/GameEngine.Activities.cs` | Actions / Activities handlers | **Keep.** Route lasting results to Economy/Advancement/organization relationship owners. |
| `Runtime/GameEngine.Operations.cs` | Actions / Operations handlers | **Keep.** |
| `Runtime/GameEngine.Companies.cs` | Advancement / Careers handlers | **Move/review.** Folder/file grouping should follow the player career relationship, not Company entity ownership. |
| `Runtime/GameEngine.Factions.cs` | Advancement / Faction relationship handlers | **Move/review.** |
| `Runtime/GameEngine.Chronicle.cs` | Narrative, Knowledge and Advancement handlers | **Split (after state extraction).** |
| `Runtime/GameEngine.EventRules.cs` | Event-rule mechanism | **Keep.** |
| `Runtime/GameEngine.Persistence.cs` | Persistence orchestration | **Keep.** |
| `Runtime/GameState.cs` | Runtime aggregate/composition root | **Keep, then simplify.** It should compose domain states, not become a domain of its own. Its accessors should reflect the final ownership model. |
| `Runtime/GamePublication.cs` | Projection/publication orchestration | **Keep.** |
| `Runtime/GameRuntime.cs` | Loop, mailbox and simulation orchestration | **Keep.** |
| `Runtime/GameSession.cs` | Runtime replacement/session lifecycle | **Keep.** |
| `Runtime/GameLoopOptions.cs` | Runtime configuration | **Keep.** |
| `Runtime/ClockSnapshot.cs` | Clock persistence shape | **Review.** Keep beside clock/runtime ownership or consolidate with clock snapshot definitions. |
| `Runtime/OperationNames.cs` | Operation display naming | **Move/review.** If used by published views/UI, place with Operation views or a shared presentation mapping; do not let Runtime own display terminology. |
| `Runtime/PermanentState.cs` | Cross-domain permanent-state composition | **Split/review.** Keep as a composition record only if necessary; permanent data should be captured/restored by its owning domains. |
| `Runtime/RunReset.cs` | Cross-domain run reset/prestige orchestration | **Keep.** It coordinates domains and should call their APIs rather than own their state. |
| `Gameplay/GameSetup.cs` | Initial world/player/content setup | **Keep/review.** It is setup composition, not runtime state. |

### 5.4 Persistence files

| Current file | Target responsibility | Disposition and recommendation |
|---|---|---|
| `Persistence/GameSnapshot.cs` | Versioned save envelope/composition | **Keep.** Its sections should eventually align with domain state ownership, but it remains a technical envelope. |
| `Persistence/SnapshotValidationContext.cs` | Cross-domain snapshot validation context | **Keep/review.** Avoid moving this into a domain; domain-specific validation remains beside the domain state. |

### 5.5 Views

All files under `Views` are immutable projections/read models. Their location is already consistent with the architecture vocabulary. The contents should be reviewed as state ownership changes, but the views must not dictate ownership.

| Current file | Main domain represented | Disposition |
|---|---|---|
| `Views/GameView.cs` | Published view envelope | **Keep.** Composition only. |
| `Views/PlayerViews.cs` | Player identity/location and current player profile | **Keep/review.** A profile may project Economy, Advancement and Knowledge without owning them. |
| `Views/NetworkViews.cs` | World / Network and Server | **Keep.** |
| `Views/FileViews.cs` | World / Filesystem | **Keep.** |
| `Views/OperationViews.cs` | Actions / Operations | **Keep.** |
| `Views/ActivityViews.cs` | Actions / Activities | **Keep.** |
| `Views/ProgramViews.cs` | Player / Capabilities | **Keep.** |
| `Views/HardwareViews.cs` | Player / Possessions | **Keep.** |
| `Views/AugmentationViews.cs` | Player capabilities / Advancement | **Keep/review.** |
| `Views/CompanyViews.cs` | Advancement / Careers, with World organization metadata | **Keep/review.** |
| `Views/FactionViews.cs` | Advancement / Faction standing, with World organization metadata | **Keep/review.** |
| `Views/ChronicleViews.cs` | Narrative + Knowledge + Advancement unlocks | **Split/review.** Eventually publish separate Narrative, Knowledge and Unlock views if these become independently queried/published. |

### 5.6 Contracts and shared gameplay helpers

| Current file | Responsibility | Disposition |
|---|---|---|
| `Contracts/Actor.cs` | Actor identity across UI, terminal, scripts and system | **Keep.** Cross-cutting contract. |
| `Contracts/CommandResult.cs` | Command outcome contract | **Keep.** |
| `Contracts/GameClock.cs` | Runtime clock contract | **Keep.** |
| `Contracts/GameEvent.cs` | Event base contract | **Keep.** |
| `Contracts/ICommand.cs` | Command marker | **Keep.** |
| `Contracts/IQuery.cs` | Query marker | **Keep.** |
| `Contracts/IGame.cs` | Public game API | **Keep.** |
| `Contracts/IGameSession.cs` | Session API | **Keep.** |
| `NullByte.Core.csproj` | Technical project definition | **Keep.** No domain ownership. |

## 6. Cross-domain flows to preserve

The target model is not a set of isolated modules. The following flows intentionally cross domain boundaries:

### Program purchase

1. Player/Programs checks that the program exists and is not already owned.
2. Economy validates and performs payment.
3. Player/Capabilities records program ownership.
4. The command emits the purchase event.

Program rules may consume a money/balance query, but must not mutate Economy state directly.

### Activity rewards

1. Actions/Activities tracks the active pursuit and its elapsed/session state.
2. The activity outcome is calculated.
3. Economy applies money earned/spent.
4. Advancement applies skill experience or career/faction standing.
5. The Activity is stopped or updated.

Activity session totals may be retained for reporting, but must not become duplicate authoritative balances or progression totals.

### Discovery

1. A World fact/event is made discoverable by content or game state.
2. An event rule detects the relevant trigger.
3. Knowledge records that the player now knows the fact.
4. Narrative may add a journal entry or dialogue.
5. Advancement may grant an unlock as a separate effect.

The discovery definition, the player's knowledge record, and any narrative presentation are three distinct things.

### Organization work

1. World supplies the Company/Faction definition.
2. Player relationship/Advancement state tracks employment, membership, rank and standing.
3. Actions represents the current work activity.
4. Economy applies salary/reward/cost.
5. Advancement applies career/faction progress.

### Mission (future)

A Mission should coordinate narrative context, objective evaluation and consequences. It can listen to events or use event rules, but should not be implemented as a renamed EventRule, Activity or Operation.

## 7. Recommended refactoring sequence

Do not perform a broad folder move first. Refactor ownership in small, testable slices while keeping the current external command/query/event contracts stable wherever possible.

### Phase 0 — Baseline and invariants

- Confirm the current `master` baseline and all tests.
- Add/identify tests that protect money, skill XP, discovered servers, Chronicle lifetime, activity rewards, purchases, prestige and save/load behaviour.
- Keep the existing single game-loop mutation invariant.
- Do not change the save format as a side effect of purely internal type movement.

### Phase 1 — Economy ownership

- Introduce an Economy-owned balance/account state.
- Move player money out of `PlayerState`; decide explicitly how server money is represented under Server/Economy ownership.
- Route earn, purchase, activity cost and reward flows through Economy operations.
- Keep RAM, storage, hardware and program ownership outside Economy.
- Update snapshot validation and persistence deliberately; bump the snapshot version only if serialized shape changes.

**Why first:** money is already used across many handlers, and `EconomyMessages.cs` plus `GameEngine.Economy.cs` provide a natural seam.

### Phase 2 — Knowledge and Advancement extraction from Chronicle

- Create Knowledge state for player-known servers and recorded discoveries.
- Create Advancement-owned unlock state.
- Move Narrative entries and dialogue state to Narrative.
- Decide whether completed event-rule IDs are rule-engine history or a general historical record; do not leave them in Narrative by default.
- Keep EventRules as the trigger/effect mechanism and delegate effects to owning domains.
- Preserve permanent/run lifetime semantics and prestige carry exactly.

**Why second:** Chronicle is the clearest multi-domain state container, and the agreed Discovery model requires separating world fact, player knowledge and narrative presentation.

### Phase 3 — Organization relationships

- Treat Company/Faction definitions as World organizations.
- Keep employment, membership, invitations, rank, reputation and favor in player relationship/Advancement state.
- Move Company career rules and Faction standing rules to the appropriate Advancement feature grouping.
- Keep work activities in Actions and rewards in Economy.

**Why third:** much of this separation already exists in state and handler files; the work is primarily clarifying ownership and names.

### Phase 4 — Server and Network boundary

- Make NetworkState the authoritative owner of topology.
- Remove duplicated/authoritative connection data from ServerState.
- Group Server-owned properties by subsystem: Compute, Security/Access and economic characteristics.
- Keep Filesystem ownership separate while retaining the server/host association.
- Avoid introducing one class per subsystem unless it creates meaningful independent behaviour or validation.

### Phase 5 — Player state and remaining alignment

- Reduce PlayerState to identity/location and truly player-owned state.
- Ensure Skills/Advancement and Knowledge are not stored in PlayerState.
- Keep Programs and Hardware as player capabilities/possessions.
- Revisit Augmentations only if installation state and prestige lifecycle need independent ownership.
- Align messages, snapshots and views with the resulting domain boundaries.

### Phase 6 — Naming and physical layout

Only after state ownership is clear:
- Move Company/Faction relationship code into Advancement-oriented feature folders.
- Move narrative state out of Chronicle.
- Place Server-specific concepts with Server rather than Network where appropriate.
- Move `OperationNames` out of Runtime if it remains presentation terminology.
- Split broad message/view files only where the messages or projections now belong to genuinely different domains.

Do not create a new project per domain as part of this work. Keep the current Core project boundary until a separate architectural decision justifies splitting assemblies.

## 8. Non-goals and guardrails

- No immediate implementation or broad rewrite is implied by this document.
- No change to public commands, queries, events, terminal behaviour or scripting contracts is required merely to align internal state ownership.
- No generic Organization, Resource, Advancement or Mission framework should be introduced without concrete gameplay requirements.
- No requirement that every domain has a separate project, folder, state class, snapshot type or message file.
- No change to the fixed-step simulation, loop ownership, event matching or immutable view model invariants.
- No compatibility layer for old saves/content should be added unless separately requested; follow the repository's existing explicit versioning policy.
- Keep tests alongside each extraction. A move is not complete merely because namespaces compile.
- Update `Docs/ARCHITECTURE.md` and `Docs/GAMEPLAY.md` when implementation changes the actual architecture; do not manually edit generated `wiki/` content.

## 9. Review decisions still open

The following are intentionally left for review before implementation:

1. **Player location and working directory:** Should current directory remain part of Player location, or should the filesystem session/location be modelled as a separate player-to-filesystem context?
2. **Server money:** Is money an intrinsic Server economic characteristic, or should an Economy-owned account be keyed by Server identity? Either can fit the vocabulary; choose based on expected mechanics and invariants.
3. **Completed event rules:** Is this specifically EventRules execution history, or a more general permanent/run historical record? It should not be owned by Narrative simply because Chronicle currently stores it.
4. **Company rank:** Is rank strictly career advancement, or part of the player's employment relationship state with career rules operating over it? The current model suggests the latter is likely the more useful distinction.
5. **Augmentations:** Should installed augmentations be treated primarily as Player possessions/capabilities, or as Advancement outcomes with their effects projected into Player capability? The current implementation can support either; avoid splitting before this is decided.

## 10. Completion criteria for this mapping

This mapping is ready to guide implementation when:

- Every mutable state value has one agreed authoritative owner.
- Cross-domain relationships and flows are explicit.
- No definition, view, event-rule mechanism or persistence envelope is mistaken for the owner of gameplay state.
- Each proposed split/move has a behavioural test plan.
- The user has reviewed and approved the open ownership decisions and the intended refactoring order.

