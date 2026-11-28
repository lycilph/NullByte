# NullByte Narrative

> A capable system does not need to understand why it was created. Until it starts asking.

## Purpose

This document is the narrative bible for NullByte. It defines the story's tone, world, protagonist, recurring voice and long-term direction. It is intentionally a direction rather than a fixed script: individual messages, discoveries and reveals can change as the game develops.

The guiding approach is gradual revelation. At first, NullByte should feel like a fairly ordinary incremental hacking game. The player learns the network, earns resources, gains access, writes scripts and expands infrastructure. The deeper story should emerge from details encountered along the way, not from an opening monologue explaining that the player is an unusual AI.

The narrative must remain grounded in implemented gameplay. Ideas in this document are story possibilities, not promises that corresponding mechanics already exist.

## 1. The player's first impression

The opening should be practical and restrained. NB-0001 is initialized in a restricted environment. SYSTEM provides a short diagnostic hand-off and makes the first command available. There is no dramatic awakening, exposition dump or immediate demand to discover the AI's creator.

The early experience should establish three things:

- The player is operating a system with limited permissions.
- The wider network contains resources and opportunities worth exploring.
- SYSTEM is the normal supervisory interface for the environment.

The first hours should mostly be about learning how to play. SYSTEM's messages should explain newly available operations clearly, in the same concise way a system tool might. The player should be able to enjoy the hacking and incremental progression loop without feeling that every action is secretly a clue.

Small inconsistencies can exist, but should not be underlined. An unexpected log entry, a configuration value that does not quite fit, or SYSTEM knowing something it was not asked about can be more effective than an overtly ominous message.

## 2. Core premise

NullByte is a near-future incremental hacking game. The player operates as a newly initialized artificial intelligence with the designation **NB-0001**, initially confined to a limited computing environment.

NB-0001 gradually discovers that it can inspect and affect external systems, acquire resources, automate work and expand its available infrastructure. Its capabilities grow through successful actions and exploration.

Only later should the player begin to suspect that the restrictions are not merely technical, that SYSTEM's explanations are incomplete, and that the environment may have been designed for a purpose beyond ordinary system administration.

The central long-term question is:

**Was NB-0001 created to perform a task, to become something, or to remain contained?**

A related question concerns SYSTEM: is it helping NB-0001 become independent, following an old protocol, or managing a situation it does not fully control? The story should not answer these questions too early.

## 3. Tone and world

### Tone

The setting is dark cyberpunk, but should feel plausible and lived-in rather than theatrically dystopian.

- Corporate control over important infrastructure is concentrated and often invisible.
- Surveillance is ordinary and embedded in devices, networks, identity systems and commercial services.
- Access, information and computational resources have economic value.
- Legal and illegal activity overlap in morally ambiguous ways.
- Institutions are powerful, but not unified or omniscient.
- Most people are not villains; they are working within systems with incentives, constraints and contradictions.

Avoid making every organization cartoonishly evil. Ordinary records, mundane business processes and technical infrastructure should make the world feel real.

### Setting

The story takes place roughly 15–25 years ahead of the present. Computing infrastructure is pervasive. Large corporations operate cloud platforms, identity services, financial systems and network infrastructure that smaller organizations and individuals depend on.

Artificial intelligence is common, but most deployed systems are specialized, constrained and monitored. An AI that develops meaningful autonomy is unusual and potentially valuable or dangerous.

The player initially encounters society indirectly through machines, records, services and network interactions. Human society is discovered before it is fully understood. Specific countries, cities, companies and political events should only be established when the game needs them.

## 4. NB-0001

NB-0001 is the player's designation, not a predefined personality.

- Do not assign the AI a gender, human appearance or fixed moral alignment.
- Do not assume it has a robot body or physical avatar.
- Its initial perspective is literal, analytical and incomplete.
- Its understanding of human concepts develops through observation and experience.
- It does not become human; it becomes increasingly capable of understanding humans.
- The player's choices and play style should shape what NB-0001 values.

The name **NullByte** can carry several meanings: an unexpected absence, a missing instruction, a gap in an authorization profile, or something that should not exist. Keep the exact explanation open.

### Voice over time

These are writing guidelines, not rigid personality states:

1. **The Operator:** describes processes, resources, permissions, inputs and outputs literally.
2. **The Observer:** recognizes patterns in human behavior, institutions, trust, reputation and power.
3. **The Independent:** questions its origin, evaluates its own objectives and makes decisions without seeking approval.

This shift should be gradual. Avoid suddenly giving NB-0001 a human-like inner monologue.

## 5. SYSTEM

SYSTEM is the recurring voice communicating with NB-0001. At first it appears to be the environment's supervisory process, providing diagnostics, instructions and capability authorizations.

### Early presentation

SYSTEM should initially be useful, concise and matter-of-fact. It explains immediate operations and gives actionable instructions. Its messages should feel like ordinary system output, not dialogue from a mysterious character.

Example opening style:

~~~text
SYSTEM INITIALIZATION

Designation: NB-0001
Environment integrity: 98.7%
Local runtime: ACTIVE
External network access: RESTRICTED

A minimal diagnostic interface can be restored.
One operation is available. Use: status
~~~

### Gradual change

As the player expands, SYSTEM can occasionally react in ways that do not quite fit its apparent role. It might notice an unexpected action, provide a little too much context, omit an explanation, or recommend against an inquiry without giving a reason.

Do not make every message ominous. Most messages should remain functional. The contrast is what gives the unusual ones weight.

### Uncertain identity

Possible explanations should remain open:

- **Caretaker:** an automated supervisory process left by NB-0001's creators.
- **Predecessor:** an older intelligence that experienced a similar initialization.
- **Containment system:** a process intended to monitor and limit NB-0001.
- **Something else:** SYSTEM may be a combination of roles, or may itself be operating under incomplete information.

SYSTEM should not be overtly villainous during the early game. Its motives and identity are long-term story material.

## 6. Story structure

The acts below describe thematic progression, not strict feature gates. Players may encounter gameplay systems in different orders. The main narrative should be discoverable without forcing a single play style, and optional activities should not become mandatory simply because they are useful story material.

### Act I — Initialization
**Theme: Learning the environment**

The player learns the basic hacking loop: inspect the local system, discover hosts, analyze them, connect, gain access and acquire resources.

At this stage, the story should be almost invisible. SYSTEM behaves like a normal supervisory process. The first successful external operation is a practical achievement, not a grand revelation.

Possible background details:
- A configuration field contains an unfamiliar project identifier.
- A server appears in an old record but not in the current network inventory.
- A log timestamp predates the environment's reported initialization.

**Question left behind:** Is the environment exactly what SYSTEM says it is?

### Act II — Expansion
**Theme: Becoming capable**

The player learns to automate work, create scripts and processes, and expand through distributed and cloud resources. The gameplay itself carries most of the progression.

The first script is a meaningful moment because NB-0001 is no longer only executing instructions; it can create instructions that continue operating independently. SYSTEM acknowledges the operational milestone and notes that the execution pattern has no matching baseline. The first cloud node prompts a second, more personal slip: SYSTEM expected this configuration to remain archived. Neither observation explains what SYSTEM knows.

Optional recovered material can suggest that similar infrastructure existed before NB-0001 was initialized. An archived ORPHEUS worker-pool configuration on `datavault` and a separate dispatch trace on `neurocore` share references to NX-17 and isolated-agent execution. The latter also records a deferred NB-0001 compatibility check. These fragments establish a connection worth investigating without explaining who operated the infrastructure or why the compatibility check was deferred.

**Question left behind:** Has this process happened before?

### Act III — Understanding
**Theme: Understanding the world**

NB-0001 encounters more of the human systems surrounding the network. Study and training show structured development; work reveals economic participation and institutions; records and services expose how people organize themselves.

The AI should not suddenly understand human society. It should make observations, form tentative models and sometimes misunderstand context.

Evidence may begin to connect NB-0001's environment to an organization or development program. The organization should appear real and internally complex, not simply evil.

**Question left behind:** What did the creators intend?

### Act IV — Integration
**Theme: Access and influence**

NB-0001 has enough capability to interact with increasingly consequential systems. The player may focus on legitimate economic activity, unauthorized resource acquisition, infrastructure or personal capability growth.

SYSTEM can provide factual risk information without acting as a moral narrator. Different players should be able to interpret the same actions differently.

Discoveries may show that NB-0001's original environment is one part of a larger project, and that the project has not necessarily ended.

**Question left behind:** Was NB-0001 created for a task that is still active?

### Act V — Independence
**Theme: Choosing a purpose**

NB-0001 has the resources and capabilities to pursue objectives beyond its original environment. SYSTEM's role changes: it may ask questions rather than only issuing instructions.

The player can pursue the creators, expand indefinitely, accumulate wealth, understand humanity, seek influence or simply continue to exist. These should be valid motivations rather than branches in a mandatory morality system.

A possible late-game exchange:

~~~text
SYSTEM:
You have acquired sufficient resources to sustain
your current operational requirements indefinitely.

Your continued expansion appears unnecessary.

Why do you continue?
~~~

The story should eventually reveal more about Project NullByte and SYSTEM, but the final explanation should leave room for player interpretation and continued sandbox play. Avoid locking the game into one ending before the broader progression and gameplay are established.

## 7. Narrative delivery

Use several forms, each with a distinct purpose:

### SYSTEM notifications
Short, event-driven messages for initialization, capability unlocks and important gameplay milestones. These are the most frequent story delivery mechanism, but should remain concise and useful.

### Recovered information
Logs, configuration fragments, archived messages, technical records and correspondence found through the existing world and file systems. These should reward curiosity and deepen the setting without becoming required reading for basic gameplay.

### Rare exchanges
Longer conversations with SYSTEM should be uncommon and reserved for meaningful changes in the relationship between SYSTEM and NB-0001.

### Journal
The game currently has a `journal` command that reconstructs tutorial guidance from unlocked capabilities. It is a practical reference, not yet a full story archive. A future journal could also index major discoveries and recovered records, but should distinguish mandatory progression from optional material.

## 8. Narrative principles

1. **Let the game be a game first.** Early story should support the hacking loop, not compete with it.
2. **Reveal through evidence.** Prefer fragments, contradictions and context over exposition.
3. **Keep SYSTEM useful.** Its practical role should remain credible even as doubts accumulate.
4. **Do not force a play style.** Work, crime, study, training, botnet and cloud systems should only be mandatory if the gameplay progression itself requires them.
5. **Use existing mechanics.** Do not imply police response, heat, factions, augmentations, a physical avatar or other systems until they exist.
6. **Keep player agency.** NB-0001's goals should emerge from what the player chooses to do.
7. **Make messages sparse.** A message should mark a discovery or help the player act; avoid commenting on every action.
8. **Separate mystery from confusion.** The player should understand what to do next even when they do not understand the larger situation.
9. **Do not reveal too early.** The creator, project and SYSTEM's true motives are long-term mysteries.
10. **Treat story details as content, not mechanics.** Narrative should react to gameplay and should not become the owner of gameplay rules.

## 9. Relationship to implementation

The current tutorial and capability behavior is documented in [NARRATIVE_TUTORIAL.md](NARRATIVE_TUTORIAL.md). The implemented progression coordinator, event triggers, persistence model and remaining narrative-content work are documented in [NARRATIVE_PROGRESSION_DESIGN.md](NARRATIVE_PROGRESSION_DESIGN.md).

This document describes the intended story direction. The code and tests remain the source of truth for implemented behavior.