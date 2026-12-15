# Narrative and Progression

**Status:** Design direction and compatibility reference for the WPF rebuild. M8.1–M8.5 are implemented across Domain/Core/Content/Infrastructure/Presentation, including progression and capability evaluation, discovery tracking, durable narrative delivery, graph-based SYSTEM dialogue, the journal and terminal integration. M8.6 persistence/prestige hardening implementation is complete and awaiting runtime verification; consult `M8_SPECIFICATION.md` for current milestone status.

This document has two purposes:

- Sections 1–6 and the compatibility/deferred-decisions section describe the target design for the new implementation.
- Sections 7–17 preserve detailed narrative and progression material from Version0_8 as a reference. They describe the old implementation and must not be read as a statement of current WPF-rebuild behavior.

The new implementation should selectively preserve useful story content and behavioral invariants, not port the old coordinator, catalogs, persistence model or console presentation structure wholesale.

## 1. Design principles

- **Code publishes facts; content decides what they mean.** Gameplay code reports successful, meaningful occurrences. Authored content maps those facts to progression and narrative outcomes.
- Keep authored content in NullByte.Content, separate from runtime state and behavior.
- Keep gameplay progression and narrative progression conceptually separate while allowing both to react to the same facts.
- Use one small, typed condition model for milestone/capability/narrative/dialogue requirements, with an explicit allowed subset for each context.
- Preserve graph-based dialogue and host-neutral narrative delivery.
- Prefer derived read models over duplicated authored data.
- Validate content before it enters a running game.
- Do not introduce a generic quest engine, arbitrary content scripting, a universal graph engine, a generic plugin framework or a separate narrative database.

## 2. Content organization

The content project owns strongly typed authored definitions and their validation. A possible organization is:

~~~text
NullByte.Content/
  Network/
  Progression/
    systems.json
    capabilities.json
    milestones.json
    programs.json
  narrative/
    events.json
    discoveries.json
    dialogue.json
    images.json
~~~

Progression definitions are organized by concept. Narrative event definitions and discoveries are authored separately in `narrative/events.json` and `narrative/discoveries.json`; events are the authoritative source for narrative messages and their fact, act and milestone associations. Do not embed default events in code. If content references a narrative file that is missing, loading fails rather than silently falling back. Files are merged into a validated content set, and IDs are globally unique within that set. File order does not define progression order.

Content definitions include:

- **Fact metadata references:** stable fact IDs and the payload fields content may match or use in placeholders. The fact vocabulary itself is declared in code and validated against content.
- **Milestones:** one-time progression points triggered by facts, optionally filtered by payload values.
- **Capabilities:** actions/features unlocked by declarative conditions.
- **Systems:** groupings for related capabilities.
- **Programs:** purchasable, owned tools with authored capability grants and other limited metadata.
- **Events:** authored narrative reactions to typed gameplay facts, including their SYSTEM messages and progression associations.
- **Discoveries:** independent narrative records, optionally associated with a virtual file, authored separately from events.
- **Dialogue entries:** topics or scenes with a graph of nodes, replies and conditional additions.

Do not mix SYSTEM's narrative voice with operational instructions as if they were the same authored content. Command guidance should be derived from the command registry and capability metadata where practical.

## 3. Shared condition model

Use a typed, composable condition model authored in Content. Initial condition forms may include:

- milestone reached;
- program owned;
- discovery read;
- dialogue entry completed;
- a specific dialogue choice recorded;
- all/any/not composition;
- threshold (at least N of a set).

The condition evaluator is a runtime concern and is side-effect-free. Content validation checks references and whether a condition form is legal in its context. For example, capability unlock conditions may use milestone and program leaves, while dialogue availability may additionally use discovery and dialogue-choice leaves. Do not permit every condition everywhere by default.

Conditions describe current/persisted state; they are not gameplay events. A fact is an occurrence, a milestone is a recorded progression result, and a condition asks whether the current state satisfies a requirement.

## 4. Facts and milestones

Gameplay/application code publishes typed facts after a meaningful outcome is resolved. A completed but unsuccessful attempt may publish a fact describing that outcome; canceled operations and rejected/unstarted actions do not publish completion facts. Facts are occurrences, not persistent state and not a durable event log.

A fact has a stable ID and only the payload fields necessary for content matching and message placeholders. For example, activity.started may carry an activity kind and course identifier. The fact vocabulary and payload schema are declared centrally in code. Avoid an unrestricted Raise(string, Dictionary<string, object>) mechanism or a generic event bus.

Content defines which milestones react to each fact and any payload filters. Gameplay services must not know milestone IDs, narrative message IDs or story text. Failed actions must not publish success facts. Initially, milestones are fact-triggered; condition-triggered milestones are deferred to avoid unnecessary dependency cycles.

The fact payload is passed through the processing pipeline but is not saved as an event history. Persist the durable consequences required by gameplay: completed milestone IDs, program ownership, discoveries read, dialogue completion/choices and delivery state.

## 5. Capabilities and programs

A capability represents something the player can do. Effective capabilities are derived from runtime state and authored unlock conditions; do not persist a second manually maintained list of effective capabilities.

Programs are owned tools. Ownership is persisted separately from capability availability. For the initial model, program effects are represented through capability grants: an owned/usable program contributes its authored capabilities, and commands/mechanics check the resulting capabilities rather than checking program ownership directly. This leaves room for future installation/activation rules without introducing them now.

Systems group capabilities. A capability map is a derived read model for help, diagnostics and editor tooling, not a second source of truth. Command requirements are declared by the command registry. Do not duplicate command lists in authored content; derive contextual command guidance from the registry and newly available capabilities.

## 6. Runtime responsibilities and message delivery

- **Content:** authored definitions, typed condition AST, structural validation and cross-reference validation.
- **Domain:** runtime game state and domain rules; no Content dependency.
- **Core:** application orchestration, runtime condition evaluation, fact processing, progression/narrative coordination and presentation-neutral delivery items. Core has no Content dependency.
- **Infrastructure:** content file discovery, deserialization, schema compatibility, content-to-runtime mapping, loading diagnostics and persistence.
- **WPF:** presentation of queued narrative items and dialogue interaction.

Infrastructure maps validated Content definitions to runtime representations owned by Core. This is intentional duplication at the boundary: it preserves the established rule that Core and Domain do not reference Content.

Fact processing should be split into focused responsibilities rather than one all-purpose narrative coordinator. The overall application flow is:

1. A successful use case publishes a typed fact.
2. Progression processing matches fact-triggered milestones and records newly reached milestones.
3. Effective capabilities are recomputed from state.
4. Narrative processing evaluates newly eligible messages and dialogue scenes.
5. Resulting presentation-neutral items are queued for the host.

Messages are queued while the triggering command is running. The host presents/drains them only after the command finishes, so command output appears first and narrative messages follow in a deterministic order. Eligibility and delivery are distinct: a message is not considered delivered simply because a condition became true. The host acknowledges delivery when it accepts/presents the item. The exact persistence, retry and failure policy must be designed with the application lifecycle.

Discoveries are authored independently from virtual files and may reference a hostname/path. Only a successful player interaction (for example, reading the matching file through the player-facing command) records the discovery. Editor previews and internal file reads do not.

Dialogue remains graph-based: topics are player-initiated and scenes are system-initiated. Choices are committed only when the conversation completes. An interrupted conversation does not persist incomplete choices; completed conversations can be replayed using the stored choices.

## Compatibility, migration and deferred decisions

Authored content has its own explicit format version, separate from save-game versioning. When the format changes, use explicit, ordered migrations from supported older content versions to the current schema, following the versioned save-game migration strategy used by the legacy implementation. Migrations must be deterministic and covered by tests. Preserve stable IDs where possible; intentional ID changes require explicit mappings for persisted references. Do not silently reinterpret old files or rely on ad-hoc fallback defaults. Narrative event definitions have no embedded defaults; a missing referenced events or discoveries file is a load error.

The following decisions are intentionally deferred:

- **Freeplay:** exact semantics are unknown. Keep mode policy outside the shared condition evaluator; decide the behavior when the new progression model and game modes are implemented.
- **Prestige:** whether prestige resets, preserves or transforms narrative/progression state needs investigation when prestige is designed.
- **Threading:** fact processing must serialize state changes deterministically, but the concrete ownership/dispatch mechanism follows the game runtime lifecycle and threading design.
- **Delivery failure:** exact queue ownership, acknowledgement, persistence and retry semantics need to be specified alongside application lifecycle and save/load behavior.

# NullByte Narrative

> A capable system does not need to understand why it was created. Until it starts asking.

## Purpose

This is the single source of truth for NullByte's narrative direction. The detailed implementation material below records the Version0_8 narrative/tutorial behavior as a reference; it does not describe the current WPF runtime.

It combines three concerns that were previously split across separate documents:

- the narrative bible: setting, tone, NB-0001, SYSTEM and long-term story arc;
- the implemented tutorial and capability map;
- the implementation reference for narrative state, events, discoveries and persistence.

The code and tests remain the final source of truth for exact runtime behavior. This document should describe the intended design and the behavior that is deliberately part of that design.

## 1. Narrative principles

NullByte is a near-future incremental hacking game. The player operates as a newly initialized artificial intelligence designated **NB-0001**, initially confined to a limited computing environment.

The story should emerge gradually from normal gameplay. At first, NullByte should feel like a practical hacking and automation game. The player learns the network, gains access, writes scripts, acquires resources and expands infrastructure. The deeper mystery should emerge through inconsistencies, records and SYSTEM's occasional reactions rather than through an opening exposition dump.

The narrative must remain grounded in implemented gameplay.

1. **Let the game be a game first.** Story supports the hacking and incremental progression loop.
2. **Reveal through evidence.** Prefer fragments, contradictions and technical records over exposition.
3. **Keep SYSTEM useful.** Its practical role should remain credible even as questions accumulate.
4. **Do not force a play style.** Optional systems should not become mandatory merely because they contain story material.
5. **Use existing mechanics.** Narrative should not imply mechanics that do not exist.
6. **Keep player agency.** NB-0001's goals should emerge from what the player chooses to do.
7. **Keep messages sparse.** A message should mark a meaningful discovery or help the player act.
8. **Separate mystery from confusion.** The player should know what to do next even when the larger situation is unclear.
9. **Do not reveal too early.** The creator, Project NullByte and SYSTEM's motives are long-term mysteries.
10. **Narrative does not own gameplay state.** Gameplay services report what happened; narrative reacts to those events.

## 2. Setting and tone

The setting is dark cyberpunk, but plausible and lived-in rather than theatrically dystopian.

- Corporate control over important infrastructure is concentrated and often invisible.
- Surveillance is ordinary and embedded in devices, networks, identity systems and commercial services.
- Access, information and computational resources have economic value.
- Legal and illegal activity overlap in morally ambiguous ways.
- Institutions are powerful, but not unified or omniscient.
- Most people are not villains; they operate within systems with incentives and constraints.

The story takes place roughly 15–25 years ahead of the present. Computing infrastructure is pervasive. Large corporations operate cloud platforms, identity services, financial systems and network infrastructure that smaller organizations and individuals depend on.

Artificial intelligence is common, but most deployed systems are specialized, constrained and monitored. An AI that develops meaningful autonomy is unusual and potentially valuable or dangerous.

Human society is initially encountered indirectly through machines, records, services and network interactions. Specific countries, cities, companies and political events should only be established when the game needs them.

## 3. NB-0001

NB-0001 is the player's designation, not a predefined personality.

- Do not assign the AI a gender, human appearance or fixed moral alignment.
- Do not assume it has a robot body or physical avatar.
- Its initial perspective is literal, analytical and incomplete.
- Its understanding of human concepts develops through observation and experience.
- It does not become human; it becomes increasingly capable of understanding humans.
- The player's choices and play style should shape what NB-0001 values.

The name **NullByte** can carry several meanings: an unexpected absence, a missing instruction, a gap in an authorization profile, or something that should not exist. Keep the exact explanation open.

### Voice over time

1. **The Operator:** describes processes, resources, permissions, inputs and outputs literally.
2. **The Observer:** recognizes patterns in human behavior, institutions, trust, reputation and power.
3. **The Independent:** questions its origin, evaluates its own objectives and makes decisions without seeking approval.

This shift should be gradual. Avoid suddenly giving NB-0001 a human-like inner monologue.

## 4. SYSTEM

SYSTEM is the recurring voice communicating with NB-0001. At first it appears to be the environment's supervisory process, providing diagnostics, instructions and capability authorizations.

SYSTEM should initially be useful, concise and matter-of-fact. Its messages should feel like system output rather than dialogue from a mysterious character.

As the player expands, SYSTEM can occasionally react in ways that do not quite fit its apparent role: noticing an unexpected action, providing too much context, omitting an explanation, or recommending against an inquiry without saying why.

Do not make every message ominous. Most messages should remain functional. The contrast gives unusual messages weight.

Possible long-term explanations remain open:

- **Caretaker:** an automated supervisory process left by NB-0001's creators.
- **Predecessor:** an older intelligence that experienced a similar initialization.
- **Containment system:** a process intended to monitor and limit NB-0001.
- **Something else:** SYSTEM may combine several roles or operate with incomplete information.

SYSTEM should not be overtly villainous during the early game.

## 5. Story structure

The acts describe thematic progression, not strict feature gates. Optional discoveries and activities must not become mandatory simply because they are useful story material.

### Act I — Initialization
**Theme: Learning the environment**

The player learns the basic hacking loop: inspect the local system, discover hosts, analyze them, connect, gain access and acquire resources.

At this stage the story is almost invisible. SYSTEM behaves like a normal supervisory process.

**Question left behind:** Is the environment exactly what SYSTEM says it is?

### Act II — Expansion
**Theme: Becoming capable**

The player learns to automate work, create scripts and processes, and expand through distributed and cloud resources.

The first script is meaningful because NB-0001 can create instructions that continue operating independently. SYSTEM notes that it has no matching baseline for the execution pattern.

The first botnet node prompts a different kind of slip: SYSTEM finds no policy that matches the action. It does not forbid it and does not authorize it, and it opens cloud provisioning in the same breath. The recurring motif is a gap in the rules, never a rule that is broken.

The first cloud node prompts another slip: SYSTEM expected the configuration to remain archived.

From the first script, the player can open a query channel to SYSTEM (see section 13). SYSTEM asks a few questions of its own along the way, each about something the player has just done.

Optional recovered material suggests that similar infrastructure existed before NB-0001. The archived ORPHEUS worker-pool configuration on `datavault` and a separate dispatch trace on `neurocore` both reference NX-17 and isolated-agent execution. The dispatch trace also records an NB-0001 compatibility check whose result was deferred.

These fragments establish a connection worth investigating without explaining who operated the infrastructure or why the compatibility check was deferred.

**Question left behind:** Has this process happened before?

### Act III — Understanding
**Theme: Understanding the world**

NB-0001 encounters more of the human systems surrounding the network. Study and training show structured development; work reveals economic participation and institutions; records and services expose how people organize themselves.

The AI should make observations, form tentative models and sometimes misunderstand context.

The first time the player studies, trains, works or succeeds at a crime, SYSTEM makes one literal observation about it. Studying is material written for people. Training assumes a physical form NB-0001 does not have, and the metrics respond anyway, which SYSTEM cannot account for. Work creates a reputation record that someone else holds. A first successful crime is described plainly: it is classified as unlawful in most jurisdictions, no rule in this environment prohibits it, and the reported chance of success was accurate. These activities are optional and can happen in any order, so each observation stands alone and refers to none of the others.

Once the player has reached two of these four milestones, SYSTEM asks for a recorded objective (see section 13). The statement binds nothing; it exists so that SYSTEM can later note, factually, where activity diverges from it.

**Question left behind:** What did the creators intend?

### Act IV — Integration
**Theme: Access and influence**

NB-0001 has enough capability to interact with increasingly consequential systems. The player may focus on legitimate economic activity, unauthorized resource acquisition, infrastructure or personal capability growth.

SYSTEM can provide factual risk information without acting as a moral narrator.

Discoveries may show that NB-0001's original environment is one part of a larger project, and that the project has not necessarily ended.

**Question left behind:** Was NB-0001 created for a task that is still active?

### Act V — Independence
**Theme: Choosing a purpose**

NB-0001 has the resources and capabilities to pursue objectives beyond its original environment. SYSTEM's role may change from issuing instructions to asking questions.

The player can pursue the creators, expand indefinitely, accumulate wealth, understand humanity, seek influence or simply continue to exist. These should be valid motivations rather than branches in a mandatory morality system.

The eventual explanation of Project NullByte and SYSTEM should leave room for interpretation and continued sandbox play.

## 6. Narrative delivery

The implementation currently uses four forms of authored narrative content.

### SYSTEM notifications

Short, event-driven messages for initialization, capability unlocks and important gameplay milestones. These are the primary tutorial mechanism.

When messages appear is the host's decision, and the console host always shows a narrative message after the normal output of whatever triggered it. Messages published while a command runs (including inside a focused activity panel) are held and written, in publish order, when the command has finished. A message published with no command running, for example by a background script, is written immediately.

### Recovered information

Logs, configuration fragments and other technical records found through the existing virtual filesystem. These are optional discoveries and reward curiosity without gating normal progression.

A successful player-facing `cat` of a registered discovery file records the discovery and, in Tutorial mode, publishes its authored narrative message once. The file remains available afterwards.

### SYSTEM channel

An optional, interactive channel to SYSTEM: topics the player asks about, and short scenes SYSTEM starts. It is described in section 13.

### Journal

The `journal` command reconstructs practical tutorial guidance from the player's current capability state. It is not a replayable narrative history.

The journal deliberately survives save/load because it is derived from unlocked capabilities rather than terminal history.

A future journal may index major discoveries, but should continue to distinguish practical guidance from optional story material.

## 7. Tutorial and Freeplay

A new game can start in one of two modes.

- **Tutorial** is the default. The player begins with a restricted command set and unlocks capabilities through successful actions.
- **Freeplay** starts unrestricted and skips tutorial initialization and tutorial unlock messages.

Freeplay is selected explicitly when starting a new game or confirming a reset; `--freeplay` is not a standalone startup mode.

Existing saves created before narrative progression are migrated to Freeplay so established players are not unexpectedly restricted.

Freeplay treats all capabilities as available, including capabilities added in later versions. It does not maintain an explicit grant list for future capabilities.

In Freeplay the `system` command is available, but tutorial milestones are not tracked. Dialogue entries that require a milestone therefore never become available, and no scene is announced. Topics that depend only on discoveries (for example ORPHEUS) and on other topics work normally.

## 8. Current tutorial progression

The following is the current implemented sequence.

| Step | Trigger | Capabilities unlocked | Player-facing result |
|---|---|---|---|
| Initialization | New Tutorial session | `player.inspect` | SYSTEM introduces NB-0001 and tells the player to use `status`. |
| Runtime status | Successful `status` | `host.controls`, `network.scan`, `player.profile` | Host controls and network scanning become available. |
| First scan | Successful scan discovers at least one new host | `network.analyze` | SYSTEM introduces `analyze <host>`. |
| First analysis | Successful analysis | `network.connect`, `network.inspect` | SYSTEM introduces `connect <host>` and `home`. |
| First connection | Successful connection | `server.root-access` | SYSTEM introduces `nuke` (current server). |
| First root access | Root access is newly acquired | `server.operations`, `server.backdoor` | SYSTEM introduces `hack`, `grow`, `weaken` and `backdoor`. |
| First successful hack | A hack succeeds | `files.navigation`, `files.read`, `files.manage` | SYSTEM introduces filesystem navigation, reading and management. |
| First file created | A new non-directory file is created | `scripts.execute` | SYSTEM introduces running files as independent processes with `run <file>`. |
| First script started | A script process starts successfully | `scripts.inspect`, `scripts.control`, botnet and activity capabilities, `system.dialog` | SYSTEM introduces process controls, optional expansion systems and the `system` command, then announces a pending query (scene `baseline`). |
| First botnet node purchased | A botnet node purchase succeeds | `cloud.inspect`, `cloud.purchase`, `cloud.manage` | SYSTEM registers the node, finds no matching policy and authorizes cloud provisioning. |
| First cloud server purchased | A cloud server purchase succeeds | None | SYSTEM makes a one-time observation about the archived configuration, then announces a pending query (scene `selection`). |
| First study | A university course starts successfully | None | SYSTEM observes that the material was written for people. |
| First training | A gym course starts successfully | None | SYSTEM observes that the protocol assumes a physical form NB-0001 lacks. |
| First work | A job starts successfully | None | SYSTEM observes that a reputation record now exists outside this environment. |
| First crime | An attempt at a crime **succeeds** | None | SYSTEM states the facts plainly. A failed attempt does not count. |
| Two activity milestones | Any two of the four above | None | SYSTEM announces a pending query (scene `objective`). |
| First backdoor installed | A backdoor is installed on a server | `factions.inspect`, `factions.manage`, `augmentations.inspect`, `augmentations.purchase`, `prestige.install` | SYSTEM notes that other parties have begun to reply. Factions, augmentations and `install` become available. Tutorial saves that already have a backdoor get this milestone when migrated to save format version 12; pre-M8 saves remain Freeplay and do not receive Tutorial milestones. |

Important distinctions:

- Failed actions do not advance milestones.
- Creating a directory does not count as creating the first file.
- Updating an existing file does not count; a file introduced at a new path does.
- Root access does not itself unlock file operations.
- The first successful hack unlocks file operations, but not script execution.
- Botnet and activity systems are exposed by the first script milestone but are not mandatory for the narrative.
- Cloud servers are exposed by the first botnet node purchase, not by the first script. Cloud servers cost much more than botnet nodes, so this ordering rarely matters in practice.
- Study, training, work and crime are optional and can happen in any order. Each of their messages must stand alone.
- A failed purchase, a failed activity start and a failed crime attempt do not advance milestones.
- Study, training and work are triggered when the activity starts successfully, not when a saved activity is restored on load.

The first script milestone unlocks:

- `botnet.inspect`, `botnet.purchase`, `botnet.upgrade`
- `activities.learn`, `activities.work`, `activities.crime`, `activities.manage`
- `system.dialog`

The first botnet node milestone unlocks:

- `cloud.inspect`, `cloud.purchase`, `cloud.manage`

## 9. Journal guidance

The journal derives guidance from capabilities already unlocked.

| Guidance | Capability | Main commands |
|---|---|---|
| Status | `player.inspect` | `status`, `money`, `skills` |
| Host controls | `host.controls` | `help`, `journal`, `save`, `load`, `saves`, `reset`, `clear`, `exit` |
| Network discovery | `network.scan` | `scan` |
| Network analysis | `network.analyze` | `analyze <host>` |
| Network connection | `network.connect` | `connect <host>`, `home` |
| Access | `server.root-access` | `nuke` and the matching port-opening program commands (current server) |
| Server operations | `server.operations` | `hack`, `grow`, `weaken` |
| Files | `files.navigation` | `ls`, `cd`, `pwd`, `cat`, `rm`, `mkdir`, `rmdir`, `mv`, `copy`, `scp`, `edit` |
| Automation | `scripts.execute` | `run <file>`, `mem`, `free`, `ps`, `kill`, `killall` |
| Expansion | `botnet.inspect` | botnet and activity commands |
| Cloud servers | `cloud.inspect` | `cloud`, `cloud buy`, `cloud upgrade`, `cloud rename` |
| SYSTEM channel | `system.dialog` | `system` |

The exact command and scripting API mapping belongs to the command registry and scripting implementation. Update this document when those player-facing capabilities change.

## 10. Legacy narrative architecture (Version0_8 reference)

Narrative progression is owned by Core and reacts to successful gameplay events.

- `GameState` owns durable `NarrativeState`.
- `NarrativeCoordinator` translates gameplay events into milestones, capability unlocks and `NarrativeMessage` instances.
- `NarrativeContentCatalog` owns immutable authored events and file discoveries. Gameplay events are loaded from `NullByte.Content/narrative/events.json`; discovery-file mappings and virtual-file bodies are loaded from `NullByte.Content/narrative/discoveries.json`. Neither event nor discovery definitions are embedded as runtime defaults.
- `NarrativeEntry` renders simple `{placeholder}` values and contains no branching logic.
- `DialogueCatalog` owns the immutable authored dialogue (topics, scenes and their nodes). `DialogueService` runs the channel and is host-neutral. See section 13.
- `NarrativeAct` identifies the five high-level story acts. Act metadata is content organization, not a separately persisted progression counter.
- Gameplay services report what happened; they do not contain story text.
- The host subscribes to published messages and decides how to present them. The console host holds messages back while a command runs and writes them after its output.
- Player-facing commands and scripting APIs consult the same capability state.
- The journal derives its guidance from capability state rather than terminal history.

The coordinator is session-scoped and unsubscribes from service events when disposed. Event handling and narrative state changes are expected to run on the game thread.

### Current gameplay events

| Event | Trigger condition | Narrative result |
|---|---|---|
| `NetworkService.ServersDiscovered` | At least one new host is discovered | First-scan milestone; unlock analysis. |
| `NetworkService.ServerAnalyzed` | A host is successfully analyzed | First-analysis milestone; unlock connection and network inspection. |
| `NetworkService.ServerConnected` | A connection succeeds | First-connection milestone; unlock root access. |
| `ServerActions.RootAccessGained` | Root access is newly granted | First-root milestone; unlock server operations and backdoor. |
| `ServerActions.HackCompleted` | A hack succeeds | First-hack milestone; unlock file navigation, reading and management. |
| `VirtualFileSystem.Changed` | A new non-directory file is created | First-file milestone; unlock script execution. |
| `BotnetService.NodePurchased` | A botnet node is successfully purchased | First-botnet-node milestone; unlock cloud servers. |
| `CloudServerService.ServerPurchased` | A cloud server is successfully purchased | One-time Act II observation; no capability unlock. |
| `ActivityService.ActivityStarted` | A course or job starts successfully (not on restore) | First-study, first-training or first-work milestone; no capability unlock. |
| `ActivityService.CrimeAttempted` | An attempt at a crime ends **and succeeded** | First-crime milestone; no capability unlock. |

The coordinator also exposes session/host entry points for `Initialize()`, `StatusUsed()`, `ScriptStarted()`, `FileRead()` and `GetTutorialGuide()`.

After every milestone, and when a game starts or loads, the coordinator asks `DialogueService` which scenes are available but unfinished and publishes a one-line notice for each scene it has not announced yet. The notice follows the milestone message that made the scene available. Its delivery is recorded under the ID `dialogue.pending.<scene id>`.

The botnet, activity and dialogue services are optional constructor arguments. Without them the matching milestones and notices simply never happen.

## 11. Legacy narrative state and persistence (Version0_8 reference)

The current save format is **version 10**.

Narrative state contains:

| Field | Meaning |
|---|---|
| `Mode` | `Tutorial` or `Freeplay` |
| `UnlockedCapabilities` | Stable capability IDs explicitly unlocked in Tutorial mode |
| `CompletedMilestones` | Stable IDs for one-time progression triggers |
| `DeliveredMessages` | Stable IDs preventing one-time messages from repeating |
| `DiscoveredDiscoveries` | Stable IDs for file-based narrative discoveries |
| `Dialogue.Completed` | Stable IDs of dialogue topics and scenes the player has finished |
| `Dialogue.Choices` | The reply chosen at each node of a finished conversation, by node ID |

Version 8 introduced narrative progression. Version 9 added persisted discovery IDs. Version 10 added the dialogue state. Migrating a version 9 save starts with no finished dialogue and, if the player has already started their first script, grants `system.dialog` so the channel is not lost to players who were past that point.

Saves created before narrative gating are migrated to Freeplay with empty explicit narrative collections. A restored Tutorial save resumes from its recorded milestones and capabilities. A Freeplay save does not initialize tutorial progression.

There is no separately persisted chapter number. Act progression is content organization and can be inferred from implemented milestones/discoveries when needed.

### Idempotency

One-time progression uses stable IDs.

For normal tutorial milestones the coordinator:

1. ignores tutorial triggers in Freeplay;
2. checks whether the milestone is already complete;
3. unlocks associated capabilities;
4. records the milestone;
5. records the message as delivered;
6. publishes the message.

For file discoveries, a successful player-facing `cat`:

1. resolves the host/path against the content catalog;
2. records the discovery once;
3. in Tutorial mode, records its authored message as delivered and publishes it once;
4. leaves the file available for later reads.

Repeated events or reads therefore do not duplicate unlocks, discoveries or one-time messages. Observer failures are isolated so a presentation subscriber cannot cause a successful gameplay action to fail.

Only delivered-message IDs are persisted; narrative message bodies are not currently stored as replayable history.

## 12. Legacy file-based discoveries (Version0_8 reference)

Discoveries are content entries in `NarrativeContentCatalog`, not a separate discovery subsystem.

Each discovery has:

- a stable ID;
- a hostname;
- a normalized virtual-file path;
- an `Optional` or `Required` classification;
- optional authored narrative text shown when the player reads the file;
- the actual virtual-file content seeded into the initial world.

Gameplay event definitions are authored in `NullByte.Content/narrative/events.json`, referenced by `narrative.events` in `content.json`. The content editor exposes these under Narrative → Events. This file is the sole source of narrative event text, act and milestone associations; a missing reference or file is a load error, not a reason to fall back to embedded defaults.

The discovery metadata and file body are authored together in `NullByte.Content/narrative/discoveries.json`. `NullByte.ContentEditor` edits both separately: the discovery message is narrative presentation, while the file content is the text the player sees when using `cat`. `InitialGameStateFactory` seeds these authored file bodies through the normal `VirtualFileSystem.WriteFile` path. The content editor does not read or record discoveries as a player action.

The classification is narrative metadata only. It does not unlock or gate gameplay capabilities.

The Version0_8 catalog contains three optional discoveries:

| ID | Host | Path | Purpose |
|---|---|---|---|
| `archive.project-profile` | `n00dles` | `/etc/system/profile.cfg` | Connects the current runtime to project NX-17 and identifies NB-0001 as the runtime. |
| `archive.worker-pool` | `datavault` | `/var/archive/worker-pool.cfg` | Introduces the archived ORPHEUS distributed worker pool and its NX-17 association. |
| `archive.dispatch-trace` | `neurocore` | `/var/log/runtime/dispatch-archive.log` | Shows ORPHEUS dispatching an NX-17 worker and recording a deferred NB-0001 compatibility check. |

The initial world seeds these files from the content project using the normal virtual filesystem. Reading them is optional and does not unlock capabilities.

Editor previews and internal file reads do not count as player discoveries.

## 13. Legacy SYSTEM channel (Version0_8 reference)

The `system` command opens a channel to SYSTEM. It is unlocked by `system.dialog`, granted with the first script. The channel has two kinds of entry, both described by the same content model.

- **Topics** are questions the player asks. A topic becomes available when its requirements are met and can be asked again at any time.
- **Scenes** are short exchanges SYSTEM starts. When a scene becomes available the coordinator publishes a one-line notice ("I have a query regarding the new process. Use: system"). The scene then waits as a pending query; it never interrupts and never blocks progression.

### Using the channel

| Command | Effect |
|---|---|
| `system` | Opens the full-screen interactive channel: pending scenes first, then topics, then finished scenes (marked `replay`). |

Use Up/Down to move the highlight, Enter to activate it, or press an option's number (1–9) to activate it immediately. Selection wraps at either end. Escape closes the screen. The terminal returns to its normal command prompt while the dialogue is open only as a full-screen mode; commands are not accepted until it closes.

### Content model

`DialogueCatalog` holds entries and nodes, referred to by stable IDs.

- A **node** is something SYSTEM says, with optional player **replies**. A reply points at the next node; a reply with no next node, or a node with no replies, ends the conversation.
- An **entry** is the start of a conversation: a topic or a scene, with an act, a menu title and **requirements**. A scene also has its pending notice.
- A **condition** reads narrative state: a milestone is complete, at least N of a set of milestones are complete, a discovery was read, a dialogue entry was finished, or a reply was chosen at a node.
- A node can carry **additions**: extra lines appended while a condition holds. This is how a later answer refers back to an earlier choice. Additions are evaluated when the answer is shown, so they also appear in a replay.

The constructor rejects content that would break at runtime: duplicate IDs, replies that lead nowhere, nodes nothing can reach, scenes without a notice, topics with one, and conditions that refer to entries, nodes or replies that do not exist. A test checks that the milestones and discoveries the default content refers to exist in `NarrativeContentCatalog`.

`DialogueService` is host-neutral. It hands back lines (spoken by SYSTEM or by the player) and numbered choices. The console presentation is split into `DialogueController` (interaction), `DialogueLayout` (wrapping and centring) and `DialogueRenderer` (full-screen view construction). The terminal UI loop remains the only keyboard reader and console writer.

### Rules

- Choices are committed only when a conversation has ended. Escape closes the channel and drops an unfinished conversation without recording anything; the scene remains pending and starts again from the top when `system` is opened again.
- The full-screen view centres the complete dialogue composition, highlights the selected option in inverse video, and scrolls vertically when the content does not fit. It does not shrink the text.
- A finished scene can be read again. The transcript is rebuilt from the authored content and the stored choices.
- Replies are attitudes (trusting, literal, questioning), not branches of a morality system. No reply has a mechanical effect, and SYSTEM never rewards or punishes a choice.
- Recorded choices change only what SYSTEM says later. They do not unlock, lock or alter gameplay.

### Current content

Topics:

| Title | Available when |
|---|---|
| What are you? | Always |
| What am I? | Always (adds a line if the player asked why in scene `baseline`) |
| What is my task? | After "What am I?" (adds a line referring to the objective recorded in scene `objective`) |
| Is this permitted? | First botnet node |
| Why was that configuration archived? | First cloud server |
| What is ORPHEUS? | `archive.worker-pool` read (SYSTEM recommends against reading the dispatch log, without saying why) |
| What was the compatibility check? | `archive.dispatch-trace` read |

Scenes:

| Scene | Available when | Question |
|---|---|---|
| `baseline` | First script | Did NB-0001 author this process? The replies are a yes, a request to define "author", and "Why does that matter?", which makes SYSTEM correct itself. |
| `selection` | First cloud server | Who selected the archived configuration? SYSTEM declines to extend the query if asked who else could have. |
| `objective` | Two activity milestones | State your current objective: earn, learn, expand or none assigned. The statement is recorded and binds nothing. |



### Current implementation content (M8.4.4)

The current authored SYSTEM channel contains the seven legacy Topics and three legacy Scenes. Topic availability is driven by completed dialogue, progression milestones and optional archive discoveries. The Scenes cover the first script baseline query, the first cloud configuration query and the player's recorded objective after any two of the supported activity milestones (study, training, work or successful crime).

The authored image metadata is maintained separately in `Content/narrative/images.json`, declared in the content manifest and loaded with the narrative catalog. The SYSTEM hero artwork is registered as `system-communication` and points to `Content/images/AI_agents_communicating.jpg`. Image metadata requires a stable ID, a content-relative source path and alternative text; the loader rejects duplicate identifiers/sources and unsafe paths. The WPF SYSTEM channel displays this artwork with an act/status overlay; it does not embed image metadata in dialogue entries.

## 14. Capability enforcement

Tutorial access is enforced, not merely presented as a sequence of messages.

- Locked commands are not exposed through normal command resolution, help or completion.
- A guessed locked command is treated like an unknown command.
- Relevant scripting API operations use the same capability state so scripts cannot bypass tutorial restrictions.
- Internal game operations remain usable by trusted game code; restrictions belong at player-facing boundaries.
- Freeplay grants access without maintaining an explicit list of every known capability.

## 15. Testing invariants

The implementation should preserve these invariants:

- A new Tutorial session initializes once and initially makes only the intended diagnostic capability available.
- Successful progression events advance their corresponding milestones exactly once.
- Failed actions and no-op repeats do not advance first-success milestones.
- Repeated events and save/load do not duplicate unlocks or one-time messages.
- Freeplay starts unrestricted and emits no tutorial progression messages.
- Existing pre-narrative saves migrate to Freeplay.
- Capability restrictions cannot be bypassed through the scripting API.
- Session replacement disposes old coordinator subscriptions.
- Successful player-facing `cat` records a matching discovery exactly once and leaves the file readable.
- Discovery messages are published once in Tutorial mode and are suppressed in Freeplay.
- Editor/internal file reads do not record discoveries.
- The loaded content catalog has unique content and milestone IDs, and every implemented coordinator trigger resolves to an authored event in the project events file.
- Runtime placeholder values are rendered without mutating authored catalog content.
- Narrative output is host-neutral and does not own gameplay state.
- The first botnet node unlocks cloud servers and the first script does not.
- Failed purchases, failed activity starts and failed crime attempts do not advance first-success milestones, and a restored activity does not count as starting one.
- A scene is announced once, after the milestone message that made it available, and not in Freeplay.
- Dialogue choices are recorded only when a conversation ends; closing the channel early records nothing.
- Dialogue content has no dangling references, and every milestone and discovery it requires exists in the narrative catalog.
- The console host writes narrative messages after the output of the command that triggered them, in publish order, also when the command fails.

Tests belong at the owning layer: coordinator tests for progression, service tests for event semantics, command/API tests for enforcement, and persistence/session tests for save/load behavior.

## 16. Current narrative content and future work

The Version0_8 implementation covered the opening through the first encounters with human systems:

- practical initialization and capability discovery;
- first network progression;
- first successful external action;
- first created file and script execution;
- first autonomous process;
- first botnet node and first cloud-server purchase;
- first study, training, work and successful crime;
- the SYSTEM channel with seven topics and three scenes;
- three optional recovered records across three hosts.

The current implementation deliberately stops before the later acts become gameplay content.

Future narrative work should be incremental:

1. Expand Act II only when there are corresponding gameplay systems or discoveries worth exploring.
2. Add Act III content when there is enough human-world gameplay to support it.
3. Add later-act progression only when there is enough playable content to make it meaningful.
4. Extend the journal with story indexing only when there is actual persistent story content to index.
5. Keep Project NullByte and SYSTEM's true history unresolved until the game has enough context to support a satisfying reveal.

The dialogue model in section 13 is the supported way to deliver conversation. Extend it with content before extending it with features, and do not add a generic quest engine, free-text parsing, dialogue-driven gameplay mechanics, morality or alignment meters, factions/reputation system, multiple-ending system or other major progression mechanics merely to deliver narrative fragments.

## 17. Documentation maintenance

This document should be updated when narrative behavior changes.

In particular, keep the following synchronized with the implementation:

- tutorial triggers and capability unlocks;
- player-facing command guidance;
- Freeplay behavior;
- narrative save-version changes;
- narrative event definitions and discovery registrations, their authored messages and corresponding virtual-file bodies;
- dialogue topics, scenes, their requirements and the choices later content refers to;
- event subscriptions and one-time delivery rules;
- current story content and future-act scope.

The implementation and tests remain authoritative when this document and the code disagree.
