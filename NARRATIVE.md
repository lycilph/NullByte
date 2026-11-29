# NullByte Narrative

> A capable system does not need to understand why it was created. Until it starts asking.

## Purpose

This is the single source of truth for NullByte's narrative direction and its currently implemented narrative/tutorial behavior.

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

The first cloud node prompts another slip: SYSTEM expected the configuration to remain archived.

Optional recovered material suggests that similar infrastructure existed before NB-0001. The archived ORPHEUS worker-pool configuration on `datavault` and a separate dispatch trace on `neurocore` both reference NX-17 and isolated-agent execution. The dispatch trace also records an NB-0001 compatibility check whose result was deferred.

These fragments establish a connection worth investigating without explaining who operated the infrastructure or why the compatibility check was deferred.

**Question left behind:** Has this process happened before?

### Act III — Understanding
**Theme: Understanding the world**

NB-0001 encounters more of the human systems surrounding the network. Study and training show structured development; work reveals economic participation and institutions; records and services expose how people organize themselves.

The AI should make observations, form tentative models and sometimes misunderstand context.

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

The implementation currently uses three forms of authored narrative content.

### SYSTEM notifications

Short, event-driven messages for initialization, capability unlocks and important gameplay milestones. These are the primary tutorial mechanism.

### Recovered information

Logs, configuration fragments and other technical records found through the existing virtual filesystem. These are optional discoveries and reward curiosity without gating normal progression.

A successful player-facing `cat` of a registered discovery file records the discovery and, in Tutorial mode, publishes its authored narrative message once. The file remains available afterwards.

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

## 8. Current tutorial progression

The following is the current implemented sequence.

| Step | Trigger | Capabilities unlocked | Player-facing result |
|---|---|---|---|
| Initialization | New Tutorial session | `player.inspect` | SYSTEM introduces NB-0001 and tells the player to use `status`. |
| Runtime status | Successful `status` | `host.controls`, `network.scan`, `player.profile` | Host controls and network scanning become available. |
| First scan | Successful scan discovers at least one new host | `network.analyze` | SYSTEM introduces `analyze <host>`. |
| First analysis | Successful analysis | `network.connect`, `network.inspect` | SYSTEM introduces `connect <host>` and `home`. |
| First connection | Successful connection | `server.root-access` | SYSTEM introduces `nuke <host>`. |
| First root access | Root access is newly acquired | `server.operations`, `server.backdoor` | SYSTEM introduces `hack`, `grow`, `weaken` and `backdoor`. |
| First successful hack | A hack succeeds | `files.navigation`, `files.read`, `files.manage` | SYSTEM introduces filesystem navigation, reading and management. |
| First file created | A new non-directory file is created | `scripts.execute` | SYSTEM introduces running files as independent processes with `run <file>`. |
| First script started | A script process starts successfully | `scripts.inspect`, `scripts.control`, botnet, cloud and activity capabilities | SYSTEM introduces process controls and optional expansion systems. |
| First cloud server purchased | A cloud server purchase succeeds | None | SYSTEM makes a one-time observation about the archived configuration. |

Important distinctions:

- Failed actions do not advance milestones.
- Creating a directory does not count as creating the first file.
- Updating an existing file does not count; a file introduced at a new path does.
- Root access does not itself unlock file operations.
- The first successful hack unlocks file operations, but not script execution.
- Botnet, cloud and activity systems are exposed by the first script milestone but are not mandatory for the narrative.

The first script milestone unlocks:

- `botnet.inspect`, `botnet.purchase`, `botnet.upgrade`
- `cloud.inspect`, `cloud.purchase`, `cloud.manage`
- `activities.learn`, `activities.work`, `activities.crime`, `activities.manage`

## 9. Journal guidance

The journal derives guidance from capabilities already unlocked.

| Guidance | Capability | Main commands |
|---|---|---|
| Status | `player.inspect` | `status`, `money`, `skills` |
| Host controls | `host.controls` | `help`, `journal`, `save`, `load`, `saves`, `reset`, `clear`, `exit` |
| Network discovery | `network.scan` | `scan` |
| Network analysis | `network.analyze` | `analyze <host>` |
| Network connection | `network.connect` | `connect <host>`, `home` |
| Access | `server.root-access` | `nuke <host>` |
| Server operations | `server.operations` | `hack`, `grow`, `weaken` |
| Files | `files.navigation` | `ls`, `cd`, `pwd`, `cat`, `rm`, `mkdir`, `rmdir`, `mv`, `scp`, `edit` |
| Automation | `scripts.execute` | `run <file>`, `mem`, `free`, `ps`, `kill`, `killall` |
| Expansion | `botnet.inspect` | botnet, cloud and activity commands |

The exact command and scripting API mapping belongs to the command registry and scripting implementation. Update this document when those player-facing capabilities change.

## 10. Narrative architecture

Narrative progression is owned by Core and reacts to successful gameplay events.

- `GameState` owns durable `NarrativeState`.
- `NarrativeCoordinator` translates gameplay events into milestones, capability unlocks and `NarrativeMessage` instances.
- `NarrativeContentCatalog` owns immutable authored entries and file discoveries, including stable IDs, act metadata, milestone associations and discovery-file mappings.
- `NarrativeEntry` renders simple `{placeholder}` values and contains no branching logic.
- `NarrativeAct` identifies the five high-level story acts. Act metadata is content organization, not a separately persisted progression counter.
- Gameplay services report what happened; they do not contain story text.
- The host subscribes to published messages and decides how to present them.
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
| `CloudServerService.ServerPurchased` | A cloud server is successfully purchased | One-time Act II observation; no capability unlock. |

The coordinator also exposes session/host entry points for `Initialize()`, `StatusUsed()`, `ScriptStarted()`, `FileRead()` and `GetTutorialGuide()`.

## 11. Narrative state and persistence

The current save format is **version 9**.

Narrative state contains:

| Field | Meaning |
|---|---|
| `Mode` | `Tutorial` or `Freeplay` |
| `UnlockedCapabilities` | Stable capability IDs explicitly unlocked in Tutorial mode |
| `CompletedMilestones` | Stable IDs for one-time progression triggers |
| `DeliveredMessages` | Stable IDs preventing one-time messages from repeating |
| `DiscoveredDiscoveries` | Stable IDs for file-based narrative discoveries |

Version 8 introduced narrative progression. Version 9 added persisted discovery IDs.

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

## 12. File-based discoveries

Discoveries are content entries in `NarrativeContentCatalog`, not a separate discovery subsystem.

Each discovery has:

- a stable ID;
- a hostname;
- a normalized virtual-file path;
- an `Optional` or `Required` classification;
- optional authored narrative text.

The classification is narrative metadata only. It does not unlock or gate gameplay capabilities.

The current catalog contains three optional discoveries:

| ID | Host | Path | Purpose |
|---|---|---|---|
| `archive.project-profile` | `n00dles` | `/etc/system/profile.cfg` | Connects the current runtime to project NX-17 and identifies NB-0001 as the runtime. |
| `archive.worker-pool` | `datavault` | `/var/archive/worker-pool.cfg` | Introduces the archived ORPHEUS distributed worker pool and its NX-17 association. |
| `archive.dispatch-trace` | `neurocore` | `/var/log/runtime/dispatch-archive.log` | Shows ORPHEUS dispatching an NX-17 worker and recording a deferred NB-0001 compatibility check. |

The initial world seeds these files using the normal virtual filesystem/world setup. Reading them is optional and does not unlock capabilities.

Editor previews and internal file reads do not count as player discoveries.

## 13. Capability enforcement

Tutorial access is enforced, not merely presented as a sequence of messages.

- Locked commands are not exposed through normal command resolution, help or completion.
- A guessed locked command is treated like an unknown command.
- Relevant scripting API operations use the same capability state so scripts cannot bypass tutorial restrictions.
- Internal game operations remain usable by trusted game code; restrictions belong at player-facing boundaries.
- Freeplay grants access without maintaining an explicit list of every known capability.

## 14. Testing invariants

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
- The default content catalog has unique content and milestone IDs, and every implemented coordinator trigger resolves to authored content.
- Runtime placeholder values are rendered without mutating authored catalog content.
- Narrative output is host-neutral and does not own gameplay state.

Tests belong at the owning layer: coordinator tests for progression, service tests for event semantics, command/API tests for enforcement, and persistence/session tests for save/load behavior.

## 15. Current narrative content and future work

Implemented narrative content currently covers the opening through the first cloud-server expansion:

- practical initialization and capability discovery;
- first network progression;
- first successful external action;
- first created file and script execution;
- first autonomous process;
- first cloud-server purchase;
- three optional recovered records across three hosts.

The current implementation deliberately stops before the later acts become gameplay content.

Future narrative work should be incremental:

1. Expand Act II only when there are corresponding gameplay systems or discoveries worth exploring.
2. Add Act III content when there is enough human-world gameplay to support it.
3. Add later-act progression only when there is enough playable content to make it meaningful.
4. Extend the journal with story indexing only when there is actual persistent story content to index.
5. Keep Project NullByte and SYSTEM's true history unresolved until the game has enough context to support a satisfying reveal.

Do not add a generic quest engine, branching-dialogue framework, factions/reputation system, multiple-ending system or other major progression mechanics merely to deliver narrative fragments.

## 16. Documentation maintenance

This document should be updated when narrative behavior changes.

In particular, keep the following synchronized with the implementation:

- tutorial triggers and capability unlocks;
- player-facing command guidance;
- Freeplay behavior;
- narrative save-version changes;
- discovery registrations and their authored messages;
- event subscriptions and one-time delivery rules;
- current story content and future-act scope.

The implementation and tests remain authoritative when this document and the code disagree.
