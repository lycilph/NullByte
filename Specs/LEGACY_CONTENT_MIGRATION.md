# Legacy Content Migration (v0.8.5)

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Owning projects:** `NullByte.Core`, `NullByte.Presentation` (authored content under `Content/`)
**Scope:** Staged migration of the authored `v0.8.5` content pack and its gameplay/narrative behaviour into the rewritten runtime. Stage 1 restores the old world and gameplay systems. Stage 2 restores old narrative, dialogue, progression and capability gating. The work preserves the new architecture's ownership and threading invariants and extends the content/Core model only where the old semantics require it.

## 1. Context and problem

The rewrite currently ships a reduced starter pack: a 5-server network, 2 skills, 16 augmentations, 1 company with 3 ranks, 1 crime, 1 program, 2 facilities, 3 courses, 4 narrative entries and one plain dialogue scene. The preserved `v0.8.5` content is much larger:

- 50 servers and 68 connections;
- 6 skills and 23 legacy augmentation effect kinds;
- 4 facilities, 8 courses, 3 companies with 2 careers and 30 total ranks, 6 crimes;
- 8 factions with backdoor and company-reputation requirements and hacking/field/security work;
- 7 programs;
- 39 capabilities, 15 milestones and 13 narrative events;
- 3 seeded discovery files and 10 dialogue entries (7 topics, 3 scenes, 21 nodes, 5 conditional additions);
- 25 augmentations and 76 commented balance values.

The rewrite deliberately removed generic fact/capability/milestone catalogs, content-driven capability conditions, conditional dialogue fields, narrative delivery queues and hardcoded journal guidance. The old pack therefore cannot be loaded at all through the current strict `ContentLoader`.

The migration is staged so the old world and systems become playable first, while the temporary current starter narrative remains in place until the narrative/progression stage replaces it.

## 2. Goals and non-goals

### Goals

- Make the migrated pack authoritative for the old world, systems and (in Stage 2) narrative, while retaining the new hardware/Enhanced-interface bundle and home starter files.
- Preserve old content semantics, values, formulas, gating and edge-case behaviour, even where that requires extending current Core/content records and formulas.
- Keep the new hard invariants: one owner loop, typed commands/queries, immutable views/snapshots, loop-only mutation, event-payload-only rule matching (evaluated on the loop, §5.2), no I/O in handlers, validation before mutation.
- Use flat unlock IDs and C# event rules instead of restoring the legacy generic fact/capability/milestone engine.
- Expose migrated behaviour through the current terminal and Enhanced shell surfaces; do not recreate the old console-specific full-screen UI.
- Keep all content in strict JSON under `Content/` with fail-fast validation and no in-code starter content.

### Non-goals

- Importing, migrating or loading existing `v0.8.5` saves; old save versions remain unsupported.
- Migrating old `Content.Sample` or `Content.Sample/README.md`.
- Migrating the old image catalog, `system-communication` hero image or `Content/network-map.png`.
- Recreating old console full-screen dialogue rendering, old editor/VS Code integration, old process controls or old UI pages.
- Restoring removed legacy projects or generic fact/delivery/capability-engine infrastructure.
- Making old `v0.8.5` JSON files directly loadable by the runtime; old files are source material for a checked-in converted pack.

## 3. Agreed baseline and pack rules

### 3.1 Source baseline

- Source content is tag `v0.8.5` under `Content/`.
- Legacy prose that lived outside `Content/` is harvested into content in Stage 2:
  - the old `system.initialization` message text from the legacy `NarrativeContentCatalog.Default` (the console-era catalogue retained in history: designation NB-0001, restricted network, empty capability profile, “Begin with: status”);
  - the legacy journal guide entries from `GetJournalGuideQuery` (`journal.status`, `host`, `scan`, `analyze`, `connect`, `root`, `operations`, `files`, `scripts`, `expansion`, `cloud`, `factions`, `system`, and the process entries when applicable under §5.9);
  - old discovery message text/file bodies remain from `v0.8.5` `Content/narrative/discoveries.json`.
- Old production test fixtures (`test-lab` faction and `test-augmentation`) are retained as authored content.

### 3.2 What survives from the current pack

Old content replaces current starter content wherever they overlap, with these explicit exceptions retained in both stages:

- `Content/hardware.json` (the `kestrel-ix` Kestrel-IX entry), the `n00dles` seeded file `advert/new-cyberdeck.msg`, and the hardware bundle:
  - `rules.read-hardware-advert`, `rules.hardware-purchased`;
  - `unlocks.hardware-command`;
  - `entries.hardware-advert`, `entries.hardware-purchased`;
  - `journal.hardware` guide entry;
  - the `interface` command and `presentation.enhanced-interface` behavior.
- The current home starter files with their current contents:
  - `readme.txt`;
  - `notes/boot.txt`;
  - `scripts/hello.cs`.
- Current balance key `analyzeDurationSeconds` (`2.0`), merged into the old balance set.
- A new balance key `startingMoney` (`1000`), carrying over the starting money that `v0.8.5` hardcoded in `GameFactory`.

Everything else in current `narrative.json`, `activities.json`, `factions.json`, `augmentations.json`, `programs.json`, `network.json` and `balance.json` is replaced by converted old content as stages progress. The current `entries.first-hack`, `entries.first-scan`, `entries.hardware-*` remain only as part of the retained hardware bundle or temporary scaffolding exactly as specified below.

### 3.3 Stage 1 narrative handling

- During Stage 1 the current `narrative.json` (entries, discoveries, dialogue, unlocks, guide) remains in place as temporary starter scaffolding. The retained hardware bundle stays part of it.
- `narrative.json` also gains unlock definitions for the seven program grants (`tool.network-map`, `port.ssh`, `port.ftp`, `port.smtp`, `port.http`, `port.sql`, `action.nuke`), using the old names and descriptions, because Stage 1 programs already grant them.
- Old discovery file bodies are seeded into the network in Stage 1 as world files, even though discovery metadata/messages wait for Stage 2.
- Stage 2 replaces all non-hardware current narrative/dialogue/discovery/unlock/guide content with the old equivalents plus harvested prose.

### 3.4 IDs, names and conversion

- Content manifest remains the single loader entry point; format version becomes `4` in Stage 1 and `5` in Stage 2. Earlier versions are rejected; no old-format compatibility is provided.
- Old slug names become stable IDs:
  - facilities, courses, companies, careers, crimes, factions, augmentations, programs keep their old names as IDs;
  - a rank ID is a stable lowercase slug derived from its title within its career, unique within the company; its display name is the old title;
  - display names are generated by the legacy display rules (e.g. `ActivityNames.Format` title-cases activity slugs, factions/augmentations replace hyphens with spaces where legacy code did), preserving old names rather than inventing new prose.
- Old activities have no descriptions; description fields for companies/ranks/crimes become optional/empty in Core and are omitted rather than fabricated.
- Server IDs are deterministic: `SHA-256(lowercase(trimmed hostname))` first 16 bytes as a GUID, matching legacy stable ID creation. `homeServerId` and all link/file endpoints use those IDs; all 50 hostnames keep their names.
- Content conversion is deterministic and reproducible. A checked-in one-off script under `Scripts/` may produce the checked-in JSON; runtime never reads the old format.

## 4. Stage 1 — world and systems

### 4.1 Network and seeded world

- Migrate all 50 old servers with exact stats: money bounds, starting money, minimum/starting security, base difficulty, required hacking level, growth parameter, RAM (`ramGb` → `maximumRam`), supported ports (`ssh`, `ftp`, `smtp`, `http`, `sql`), required ports and root access. Only `home` starts rooted.
- Migrate all 68 old connections as server-ID links. Links are undirected for traversal and deduplicated/validated as in current `GameSetup`.
- Seed files:
  - retained home files (`readme.txt`, `notes/boot.txt`, `scripts/hello.cs`);
  - retained `n00dles` `advert/new-cyberdeck.msg`;
  - old discovery file bodies: `n00dles/etc/system/profile.cfg`, `datavault/var/archive/worker-pool.cfg`, `neurocore/var/log/runtime/dispatch-archive.log`.
- Keep old server hostnames and topology; `home` links to `n00dles`, `kiosk-04`, `campus-wifi` and `mill-office` as in old content.

### 4.2 Balance and core formulas

- `Content/balance.json` becomes strict JSON (no comments) with all 76 old values verbatim, including `hackTimeMultiplier = 5`, plus `analyzeDurationSeconds = 2.0` and `startingMoney = 1000`.
- Every fresh run, whether a new game or after prestige, starts with `startingMoney`. A restored save keeps its saved money. Without it a new Tutorial game cannot progress: `nuke` must be bought, and work and crime stay locked until the first script.
- `BalanceConfig`, `BalanceDocument` and `BalanceConfig.Validate` include all old keys:
  - six skill multipliers (`hacking/strength/defense/dexterity/agility/charismaSkillMultiplier`);
  - `hackingIntelligenceBonus`, `hackingSpeedMultiplier`;
  - `crimeExperienceMultiplier`, `crimeFailureExperienceFactor`, `crimeSkillDivisor`, `crimeMoneyMultiplier`;
  - `jobSalaryMultiplier`, `jobExperienceMultiplier`, `jobReputationMultiplier`, `jobReputationSkillDivisor`;
  - `factionFieldWorkFactor`, `factionSecurityWorkFactor`.
- Formulas match the legacy rules using these values:
  - skill effective level uses each skill's balance multiplier and installed augmentation modifier;
  - hack chance and hack duration include `hackingIntelligenceBonus`; duration includes `hackingSpeedMultiplier` and `hackingSpeed` modifier; grow amount includes `hackingGrow` modifier; hacking experience includes per-skill experience modifier;
  - botnet production and cost use their balance multipliers and `botnetProduction`/`botnetCost` modifiers, with `botnetCost` treated as a multiplicative price factor (`0.9` reduces cost, matching the authored augmentation description rather than legacy code's division);
  - all job/crime/faction formulas use the legacy weights, floors, divisors, factors and modifiers described below.
- Validation rejects non-finite/negative/out-of-range values at setup as before.

### 4.3 Skills and augmentations

- `SkillIds` has six skills in legacy order: `hacking`, `strength`, `defense`, `dexterity`, `agility`, `charisma`, with legacy display names. Per-skill XP remains an open map keyed by skill ID; snapshots validate all six.
- `SkillLevelGained` fires for any of the six skills when effective level changes. Player views/query results include all six skills; terminal `status` and Enhanced stats expose all six.
- Migrate all 25 old augmentations with old IDs/names/descriptions, seller faction IDs, base price, base reputation, prerequisites, repeatable flag and old effect values.
- `AugmentationModifier` gains the missing legacy kinds: `HackingGrow`, `StrengthSkill`, `DefenseSkill`, `DexteritySkill`, `AgilitySkill`, `StrengthExperience`, `DefenseExperience`, `DexterityExperience`, `AgilityExperience`, `CrimeMoney`, `CrimeSuccess`, `JobSalary`, `JobReputation`.
- All 23 legacy effect kinds are accepted by content validation and applied in the owning formulas. Restoring the old values also restores omitted effects on `ghost-protocol` (`hackingGrow`), `blackice-core` (`hackingGrow`) and `neuroflux-governor` (all six skill modifiers plus experience/faction modifiers).
- Old augmentations previously omitted (`reflex-lattice`, `dermal-plating`, `muscle-weave`, `street-instinct`, `combat-exp-array`, `silver-tongue`, `career-uplink`, `executive-presence`, `boardroom-ledger`) are included.

### 4.4 Facilities, courses and training

- `activities.json` restores the old shapes with explicit stable IDs and display names:
  - facilities: `id`, `name`, `kind` (`university` | `gym`), `experienceMultiplier`, `costMultiplier` (4 entries);
  - courses: `id`, `name`, `kind` (`university` | `gym`), `costPerSecond`, `experiencePerSecond` six-skill map, `allowedFacilityIds` (8 entries).
- Core maps `university` → Study and `gym` → Training. A course is only offered at facilities of the same kind; an empty allowed list means all facilities of that kind, not all facilities.
- `ActivityTarget` gains `Training(CourseId, FacilityId)` alongside `Study`. Focused/background behavior, tuition, facility multiplier (only when tuition > 0), class cost/experience multipliers and per-skill XP modifiers match legacy rules.
- Terminal commands:
  - `study [course] [facility]` lists/starts only university courses/facilities;
  - `train [course] [facility]` lists/starts only gym courses/facilities;
  - tab completion offers only courses/facilities of the relevant kind;
  - focused-activity panel headings/details distinguish Study and Training.
- `GetActivityCatalogQuery` and views expose facilities/courses with kind plus offers; catalog queries remain read-only.

### 4.5 Companies, careers and work

- `activities.json` restores 3 companies (`pixelworks`, `ironclad-systems`, `meridian-dynamics`), each with 2 careers (`software`, `security`), each with 5 ranks (30 ranks total).
- Each rank authors: `id`, `name` (old title), `salaryPerSecond`, `reputationPerSecond`, `experiencePerSecond`, `reputationWeights`, `reputationSkillFloor`, `requiredCompanyReputation`, `requiredSkills` (old required levels map; empty entry rank allowed).
- Company state stores per-company reputation and, per company, at most one held job `(careerId, rankId)`. Multiple companies may hold jobs simultaneously; prestige resets employment and company reputation. The active `ActivityTarget.CompanyWork` carries `CompanyId`, `CareerId`, `RankId`.
- Commands/terminal:
  - `company` lists each company with reputation, careers, ranks, requirements and held job/career/rank.
  - `company apply <company> [career]` enters a career at the highest qualified rank for current skills/reputation (at minimum entry rank). Career may be omitted only when the company has one career; multi-career companies reject omission with `company-career-required`. Applying while already employed at that company is rejected; changing companies is allowed.
  - `company work <company> [career]` starts company work. If not employed at that company, it applies to the resolved career at the highest qualified rank (same career-required rules) and starts work, matching legacy one-step work. If already employed there, omitted career uses the held career; an explicit other career switches the company job to that career at its highest qualified rank. No qualified rank for a selected career rejects with `activity-requirements-not-met`.
  - Tab completion offers careers for companies with multiple careers, qualified/available choices and company IDs.
- Work simulation follows legacy formulas:
  - salary per second = `salaryPerSecond * JobSalaryMultiplier * JobSalary modifier * rewardFactor` (mode 1 focused / `unfocusedRewardFactor` background), converted to money using legacy rounding/conversion behavior;
  - reputation per second = `reputationPerSecond * max(weightedSkillLevel, reputationSkillFloor) / jobReputationSkillDivisor * jobReputationMultiplier * JobReputation modifier * rewardFactor`, where `weightedSkillLevel = sum(weight * effectiveSkillLevel) / sum(weights)`;
  - experience per skill = `rate * jobExperienceMultiplier * rewardFactor * per-skill experience modifier`;
  - after each step, promote through consecutive ranks while company reputation and required skill levels meet the next rank; update held job and active target rank and emit `CompanyPromoted(companyId, careerId, previousRankId, newRankId)`.
- Company queries, `ActivityView` labels and terminal output show company, career and rank clearly; snapshots validate career/rank membership.

### 4.6 Crimes

- `activities.json` restores 6 old crimes: `shoplift`, `mug`, `deal-drugs`, `rob-store`, `larceny`, `grand-theft-auto`, with old duration, money reward, difficulty, experience map and successWeights.
- Core `CrimeDefinition` uses the legacy fields (`duration`, `moneyReward`, `difficulty`, `experience`, `successWeights`); descriptions are optional/empty for legacy crimes.
- Crime simulation matches legacy:
  - success chance = `clamp(sum(weight * effectiveSkillLevel) / (difficulty * crimeSkillDivisor) * CrimeSuccess modifier, 0, 1)`;
  - success reward = `moneyReward * crimeMoneyMultiplier * CrimeMoney modifier * rewardFactor`;
  - XP per skill = `rate * crimeExperienceMultiplier * (succeeded ? 1 : crimeFailureExperienceFactor) * rewardFactor * per-skill experience modifier`;
  - seeded RNG, repeat boundaries, events and stopping behavior as current; `CrimeCompleted` keeps `CrimeId`, `Succeeded`, `MoneyAwarded`, `ExperienceGained`.
- Crime query/terminal output exposes current computed success chance and success/failure XP rates; the old `mug` values replace the current starter `mug`.

### 4.7 Factions

- `activities.json`/`factions.json` restore all 8 old factions with descriptions, enemies, offered work kinds and legacy requirements:
  - `ghostline`, `nightwatch`, `blackice-circle`, `null-order`, `redline`, `ironclad-guild`, `meridian-cartel`, `test-lab`.
- Extend shared `Requirements` to support legacy fields: skill-level map (including hacking level), money, installed augmentations, `backdooredServers` (hostnames), and a company-reputation requirement map (all old content uses one entry per company where present; support map generically). Validation rejects unknown skills/companies/server names and negative values.
- Faction invitation eligibility checks effective skill levels, money, installed augmentation count, each required hostname must exist and have a backdoor, and each company reputation threshold. Enemy membership blocks invitation/joining as before. Invitations are evaluated on loop when eligibility inputs change (including backdoor installation, skill/money/reputation changes during work, company promotion, augmentation install, prestige) and emit `FactionInvited` once per newly eligible faction; requirement-free `test-lab` is invited on a fresh run.
- Faction work supports all three work kinds in content and runtime:
  - `Hacking` weights `{hacking:1}`, factor `1.0`;
  - `Field` weights `{hacking:0.1, strength:0.1, defense:0.1, dexterity:0.1, agility:0.1, charisma:0.5}`, factor `factionFieldWorkFactor`;
  - `Security` weights `{hacking:0.1, strength:0.2, defense:0.2, dexterity:0.2, agility:0.2, charisma:0.1}`, factor `factionSecurityWorkFactor`.
- Faction work rates use weighted skill level divided by `factionReputationSkillDivisor`, work-kind factor, favor bonus, `factionReputationMultiplier`, `FactionReputation` modifier, mode factor; experience awards each weighted skill its weight × `factionWorkExperiencePerSecond` × mode factor × per-skill experience modifier. Faction work target tracks work kind and gains; terminal `factions work <faction> [hacking|field|security]` supports offered kinds, defaulting to `hacking` when offered else first authored work kind; completion offers offered kinds; headings/labels show kind.
- Requirement formatting lists skills, money, installed augmentations, backdoored hostnames and company reputations.

### 4.8 Programs and stage-1 unlock-gated behaviour

- `programs.json` restores all 7 old programs with names, descriptions, prices and capability grants:
  - `network-map` ($500) grants `tool.network-map` (unlock only; there is no map surface yet);
  - `brutessh` ($1,000) grants `port.ssh` and opens SSH;
  - `ftpcrack` ($10,000) grants `port.ftp` and opens FTP;
  - `relaysmtp` ($50,000) grants `port.smtp` and opens SMTP;
  - `httpworm` ($250,000) grants `port.http` and opens HTTP;
  - `sqlinject` ($1,500,000) grants `port.sql` and opens SQL;
  - `nuke` ($100) grants `action.nuke`.
- `ProgramEffect` adds `GrantUnlockEffect(UnlockId)` in addition to `OpenServerPortEffect`; a definition may carry multiple effects. Purchasing validates/charges/adds ownership once, emits `ProgramPurchased`, applies effects in declared order, and grants each new unlock permanently (program ownership is permanent) emitting `UnlockGranted` only when it was not already effective in either lifetime. Prestige carries programs and permanent unlocks.
- `OpenServerPortCommand` continues to require an owned program with the matching port-opening effect; port capability unlocks are also recorded from program purchase for progression/guide use.
- `NukeCommand` requires the `action.nuke` unlock in addition to the existing hackable/level/required-ports checks; terminal `nuke` is unavailable/locked until `action.nuke` is held. `openport` remains driven by owned port programs.

### 4.9 Stage 1 persistence and presentation

- Save snapshot version bumps to `13`; earlier versions remain unsupported.
- Snapshot changes:
  - company state persists per-company reputation and held career/rank (`CareerId` added);
  - activity target supports `Training` (persisted shape and JSON discriminator `training`);
  - per-skill XP map persists all six skills; validation rejects unknown skills;
  - existing fields/program unlocks/port states remain.
- Restore validates all six skill keys, facilities/course kind compatibility, careers/ranks, requirement fields and activity target; prestige resets run state while preserving permanent installs/programs/unlocks/hardware/favor/home files as before.
- Presentation:
  - terminal adds `train`, extends `company` with careers and output, extends `factions` work kinds/status, updates program effects display, gates `nuke` on `action.nuke`;
  - `status`, Enhanced stats and any skill lists display six skills;
  - activity presenter/display handles Training and career/rank company work;
  - existing terminal/query tests updated; no old duplicate activity UI pages are created.

## 5. Stage 2 — narrative, dialogue and progression

### 5.1 Content replacement

- `narrative.json` replaces current entries/discoveries/dialogue/unlocks/guide with converted old content and harvested prose, while retaining the hardware bundle entries/unlocks/guide.
- Removed current starter narrative IDs: `entries.first-hack`, `entries.first-scan`, `discoveries.bootstrap-log`, `dialogues.bootstrap-log`, `unlocks.remote-connect`, `unlocks.dialogue-command` and their guides/rules. Keep `entries.hardware-advert`, `entries.hardware-purchased`, `unlocks.hardware-command`, `journal.hardware` and hardware rules.
- `narrative.json` entries include:
  - 13 old event message templates keyed by old event IDs (`system.host-controls`, `system.network-discovered`, `system.network-analyzed`, `system.network-connected`, `system.root-access`, `system.first-external-action`, `system.backdoor-installed`, `system.cloud-server-purchased`, `system.file-created`, `system.botnet-node-purchased`, `system.activity-started`, `system.crime-completed`, `system.script-started`) with all legacy placeholders;
  - harvested `system.initialization` entry.
- Discoveries restore the 3 old definitions (`archive.project-profile`, `archive.worker-pool`, `archive.dispatch-trace`) with their old message templates and optional classification metadata; file bodies are already seeded.
- Dialogue restores all 10 old entries verbatim (IDs, kind topic/scene, act, category, title, root node, requirements, pendingNotice, nodes, replies including terminal replies with no next node, and node additions with conditions).
- Unlock metadata in `narrative.json` restores all 39 old capability definitions (IDs, names, descriptions) plus retained `unlocks.hardware-command`, with `initiallyAvailable` support (only `player.inspect` is initially available; default false). Program-granted capabilities (`port.*`, `tool.network-map`, `action.nuke`) are present as metadata and unlocked by program purchase.

### 5.2 Narrative events, milestones and rendering

- Old narrative events and milestones are implemented as C# rules in the Core `EventRules` table; content holds message templates/content IDs, not triggers or state predicates. Rule IDs for milestones use the old milestone IDs so dialogue conditions can reference them.
- **Rules run on the loop.** After a command or simulation step produces events, the engine matches and applies the rule table before publishing the view and events and before completing the command result. Grants are therefore in effect for the caller's next command. Events raised by rule effects go into the same publication, after the event that caused them. This replaces the asynchronous `EventRuleService` dispatch of `ApplyRuleCommand`, which lets a fast caller (typically a script) be rejected before its unlock is applied. The change lands with the Stage 2 rules, and the matching invariant in `AGENTS.md` and `Docs/ARCHITECTURE.md` is updated with it.
- New Core events/commands for missing legacy triggers:
  - `StatusInspected`/`RecordStatusInspectedCommand` emitted when terminal `status` succeeds;
  - `ScriptStarted`/`RecordScriptStartedCommand` sent by the script host on successful launch with hostname and filename (and threads/ram cost; until RAM accounting exists report `threads = 1`, `ramCost = 0`). The host awaits this command before running any script code, so the first script can use what it unlocks.
- Milestone rules (15, run lifetime, skip in Freeplay, one-shot per run):
  - `tutorial.status.used` on `StatusInspected` → grants `host.controls`, `network.scan`, `player.profile`;
  - `tutorial.network.first-scan` on `ServersDiscovered` → grants `network.analyze`;
  - `tutorial.network.first-analysis` on `AnalyzeCompleted` → grants `network.connect`, `network.inspect`;
  - `tutorial.network.first-connection` on `ServerConnected` → grants `server.root-access`;
  - `tutorial.network.first-root` on `RootAccessGranted` → grants `server.operations`, `server.backdoor`;
  - `tutorial.network.first-hack` on `HackCompleted` with `Succeeded` → grants `files.navigation`, `files.read`, `files.manage`;
  - `tutorial.files.first-created` on `FileCreated` with `!IsDirectory` → grants `scripts.execute`;
  - `tutorial.expansion.first-script` on `ScriptStarted` → grants `scripts.inspect`, `scripts.control`, `botnet.inspect`, `botnet.purchase`, `botnet.upgrade`, `activities.learn`, `activities.work`, `activities.crime`, `activities.manage`, `system.dialog`;
  - `tutorial.expansion.first-botnet-node` on `BotnetNodePurchased` → grants `cloud.inspect`, `cloud.purchase`, `cloud.manage`;
  - `tutorial.expansion.first-cloud-server` on `CloudServerPurchased` → no capability grants;
  - `tutorial.activities.first-study` / `first-training` / `first-work` on `ActivityStarted` filtered by kind (Study / Training / CompanyWork as Work) → no capability grants;
  - `tutorial.activities.first-crime` on `CrimeCompleted` with `Succeeded` → no capability grants;
  - `tutorial.expansion.first-backdoor` on `BackdoorCompleted` → grants `factions.inspect`, `factions.manage`, `augmentations.inspect`, `augmentations.purchase`, `prestige.install`.
- Narrative event rules (13, run lifetime, skip in Freeplay) log the matching old message after their trigger; filters:
  - successful hack only for `system.first-external-action` (`{targetHostname}`, `{moneyTransferred}`);
  - non-directory creation only for `system.file-created` (`{filename}`, `{path}`, `{hostname}`);
  - `system.network-discovered` renders `{hostnames}` as comma-joined discovered hostnames;
  - `system.network-analyzed` uses analysis target hostname; `system.network-connected`/`root-access`/`backdoor-installed` use target hostname; `system.cloud-server-purchased` renders hostname/RAM/cost; `system.botnet-node-purchased` renders node index/cost; `system.activity-started` renders legacy kind name (`Study`/`Training`/`Work`) and definition ID (course ID or company ID), and does not trigger for faction work or crime; `system.crime-completed` only on success and renders crime ID/reward; `system.script-started` renders filename/hostname/threads/ram cost.
- Template renderer supports all legacy placeholders for the events above (including derived filename, nested analysis result, joined lists, decimal formatting) and writes rendered text to narrative log entries; entries preserve legacy wording. Rule effects order grants unlocks in authored order before logging the milestone message; scene queueing/notice follows after the milestone message.
- Fresh Tutorial run bootstrap grants initially available unlocks (`player.inspect`) and logs the harvested `system.initialization` message once; rejected/failed actions never trigger milestones; repeats and save/load do not duplicate completed rules or entries.

### 5.3 Freeplay mode

The two modes keep their `v0.8.5` names: **Tutorial** and **Freeplay**.

#### 5.3.1 Runtime behaviour

- Add `ProgressionMode` (`Tutorial` default, `Freeplay`) to runtime state. The mode is chosen when a run is created, cannot be changed afterwards, and survives save/load and prestige.
- Tutorial runs seed `initiallyAvailable` unlocks, evaluate tutorial milestones/events and queue/announce scenes.
- Freeplay seeds every authored gameplay unlock ID at fresh run creation (including capabilities and retained hardware unlock), ignores/skips tutorial milestone and event rules, emits no tutorial narrative entries or scene announcements, records discoveries when read without tutorial discovery message, and allows topics only when their non-milestone conditions (e.g. discovery/choice/completed topic) hold; scene availability requiring milestones therefore stays closed. Program purchase still grants its unlock effects (already available in Freeplay; no duplicate event).
- Freeplay removes capability gates only. Money, skill requirements, programs needed to open ports and the hardware needed for the Enhanced interface are unchanged.
- Prestige creates a fresh run in the existing mode and preserves permanent state as before.

#### 5.3.2 Starting a new game

A new game can be started from the terminal or from Settings. Both use the same Presentation operation.

**Terminal** (Classic and Enhanced):

- `reset tutorial` and `reset freeplay` change nothing. They explain what will be lost and how to confirm.
- `reset tutorial --confirm` and `reset freeplay --confirm` start a new game in that mode, following the `v0.8.5` `reset --confirm` convention.
- `reset` with a missing or unknown mode or argument prints usage and changes nothing.
- `reset` is never capability-gated and always appears in help and completion (`tutorial`, `freeplay`, then `--confirm`). It is a terminal command only; scripts cannot start a new game.

**Settings** (Enhanced only):

- The Settings page gets a "New game" card that shows the current mode and has two buttons: **New Tutorial game** and **New Freeplay game**.
- Either button first asks for confirmation on the page (Confirm/Cancel), stating that unsaved progress is lost and that the autosave will be overwritten. Cancel changes nothing.

**Shared behaviour** after confirmation:

- Presentation cancels all running scripts, creates a new runtime in the chosen mode and swaps it in with `IGameSession.Replace`, as `load` does. The swap is serialized with save/load so an autosave cannot interleave. If creating the runtime fails, the current game stays active and the terminal or page that asked shows the error.
- A new game carries nothing over: no permanent augmentations, programs, hardware, discoveries or home files. Manual save slots are untouched. Autosave settings, including writes blocked by a failed startup restore, are unchanged.
- The terminal discards any tentative conversation and reports which mode was started. Views, journal and interface selection refresh from the new game; without the hardware unlock the interface falls back to Classic.
- Application startup without a restored save creates a Tutorial game.

### 5.4 Capability gating and unlock behaviour

- Capability IDs remain the old string IDs (e.g. `network.scan`, `system.dialog`) as flat unlock IDs; `ChronicleState` remains the unlock store with run/permanent lifetimes. Initial unlocks are run-scoped; program-granted unlocks are permanent; milestone grants are run-scoped; Freeplay has all authored unlocks effective.
- `System` actor and internal loop operations bypass player-facing gates; Terminal/Ui/Script actors are gated. Locked terminal commands behave as unknown commands (omitted from help/completion and rejected as unknown when typed); Core handlers also validate unlock before mutation (reject `unlock-required` or legacy-equivalent rejection) so scripts/integrations cannot bypass. Current scripting adapter checks capability on query/API methods that do not dispatch a gated command (e.g. `GetPlayerAsync` requires `player.profile`); command-based script calls inherit handler gates; failures surface as `ScriptApiException` with rejection code.
- Legacy gate mapping across current equivalent surfaces:
  - `status` → `player.inspect`; successful status emits `StatusInspected`;
  - `help`, `journal`, `save`, `load`, `exit` → `host.controls`; `programs`/`programs buy` → `host.controls`;
  - `scan` → `network.scan`; `analyze` → `network.analyze`; `connect`/`home` → `network.connect`;
  - `nuke` → `server.root-access` and `action.nuke`; `openport` → `server.root-access` plus owned opener; `backdoor` → `server.backdoor`; `hack`/`grow`/`weaken` → `server.operations`;
  - `ls`/`cd`/`pwd` → `files.navigation`; `cat` → `files.read`; `write`/`mkdir`/`rm` → `files.manage`;
  - `run` → `scripts.execute`; process-inspection/control capabilities remain metadata only (no new commands invented);
  - `botnet` → `botnet.inspect`, `botnet buy` → `botnet.purchase`, `botnet upgrade` → `botnet.upgrade`;
  - `cloud` → `cloud.inspect`, `cloud buy` → `cloud.purchase`, `cloud upgrade`/`cloud rename` → `cloud.manage`;
  - `study`/`train` → `activities.learn`; `company apply`/`company work` → `activities.work`; `crime` → `activities.crime`; `activity`/`focus`/`stop` → `activities.manage`;
  - `factions`/`factions info` → `factions.inspect`; `factions join`/`factions work` → `factions.manage`;
  - `augmentations` list → `augmentations.inspect`; `augmentations buy` → `augmentations.purchase`; `install` → `prestige.install`;
  - `system`/dialogue interactions → `system.dialog`;
  - `hardware`/`interface` keep the retained hardware unlock/presentation rules, not old capability gating.
  - `reset` is not gated (§5.3.2).
- `GetPlayerProfileQuery`/profile availability follows `player.profile` on player-facing paths; `network.inspect` remains metadata unless a current surface maps to it.

### 5.5 Narrative conditions (dialogue/content)

- Introduce a constrained, loop-evaluated narrative condition model for old dialogue requirements and node additions. Supported condition kinds:
  - `allOf`, `anyOf`, `not`;
  - `milestoneCompleted(milestoneId)` (run completed milestone rule);
  - `dialogueEntryCompleted(entryId)`;
  - `dialogueChoiceRecorded(entryId, replyId)` (committed choices, plus tentative path context while resolving a conversation);
  - `discoveryRead(discoveryId)`;
  - `capabilityAvailable(capabilityId)`;
  - `programOwned(programId)`.
- Conditions are content data only for narrative/dialogue evaluation on the loop; they are not used by event-rule `Matches` predicates. Validation rejects unknown condition types/fields, blank IDs, dangling dialogue/discovery/program/capability references, and malformed combinations; referenced milestone IDs are validated against Core's known milestone/rule IDs.
- Conditions never mutate state and are evaluated read-only against authoritative state (loop-thread contexts); rule `Matches` predicates remain payload-only.

### 5.6 Dialogue runtime and persistence

- Dialogue content loader/Core records gain: entry kind (`topic`/`scene`), act, category, pendingNotice (required for scenes, absent for topics), nullable requirements condition, nodes with additions, replies with optional next node (null/absent terminates on the reply text), and terminal nodes with no replies.
- Runtime behaviour matches legacy:
  - topics are available when requirements are met (always for requirement-free topics), can be asked repeatedly; completing a topic records completion and replaces its committed reply path/choices;
  - scenes queue when requirements become true, only in Tutorial, emit a pending notice once and remain pending (run-scoped) until completed; pending notice is stored as announced so save/load does not duplicate or lose it; scenes completed are permanent and replayable from committed choices;
  - conversation resolution is tentative; `GetDialogueConversationQuery` returns current node text, evaluated additions, replies (or terminal state) without mutating; `CompleteDialogueEntryCommand(entryId, selectedReplyIds)` validates the full path and availability before atomically recording completion/choices and removing pending scene; invalid/abandoned paths mutate nothing;
  - completed entries/choice sets are permanent; pending scenes are run-scoped; prestige clears pending scenes and their announced state, so an uncompleted scene is queued and announced again when its requirements are met in the new run, while completed entries/choice sets are preserved; discoveries are permanent (recorded even in Freeplay) and their message is logged once only in Tutorial; Freeplay suppresses tutorial messages/scenes.
- Extend snapshot to version `14`: progression mode, pending scenes with announced state, ordered committed reply paths per completed entry, plus existing chronicle fields. Validation rejects unknown entries/nodes/replies/paths, duplicate/overlapping pending/completed entries, invalid mode, and missing collections; restore emits no events. Versions `<14` remain unsupported (Stage 1 version 13 also unsupported after Stage 2 update).

### 5.7 Terminal `system` command (replaces `dialogue`)

- Retire `dialogue`; add `system`, available only with `system.dialog` (or Freeplay), hidden from help/completion until unlocked.
- Commands:
  - `system` — list pending scenes first, then available topics, then completed entries marked `[replay]`; report none if empty.
  - `system <entry>` — start/open an available topic or pending scene at its root, or open a completed entry (scenes replay committed path; topics start a new tentative path). Starting/switching entries discards an unfinished tentative path without recording it.
  - `system reply <reply>` — choose a reply for the active tentative conversation; display next node plus conditional additions and replies; choosing a terminal reply/node completes and commits the path atomically.
  - `system close` — abandon the active tentative conversation without recording; pending scene remains pending.
  - Completion offers available entry IDs (and `close` while a conversation is active); `system reply` completion offers current node reply IDs; `system` help line documented.
- Terminal session holds only the tentative path (presentation state, not game state); load/session replacement discards it. Presentation issues typed Core commands/queries and never accesses mutable Core state. Pending scene notice emits a system notification once when queued; terminal output/Enhanced journal reflect old entry texts and additions.

### 5.8 Harvested journal and initialization content

- Add `system.initialization` entry and deliver it once on fresh Tutorial bootstrap (before/with `player.inspect` availability); Freeplay suppresses it. Text is harvested from the legacy message, with only obsolete command names adapted under §5.9.
- Author journal guide entries from the legacy `GetJournalGuideQuery` list and retain `journal.hardware`:
  - include `journal.status`, `journal.host`, `journal.scan`, `journal.analyze`, `journal.connect`, `journal.root`, `journal.operations`, `journal.files`, `journal.scripts`, `journal.expansion`, `journal.cloud`, `journal.factions`, `journal.system`;
  - omit `journal.processes` and `journal.process-control` from shipped guide content because the new terminal has no process inspection/control commands (`scripts.inspect`/`scripts.control` remain unlock metadata from first-script);
  - preserve legacy titles/guidance prose, but rewrite `Available commands:` lines to current terminal equivalents: e.g. files list `ls, cd, pwd, cat, write, mkdir, rm` (no `edit`/`vscode`/`mv`/`scp`); scripts list `run <file>` and `write`; root lists `nuke`, `openport`, `programs`; expansion lists current botnet/cloud/study/train/company/crime/stop/focus/activity commands; factions list `factions`, `augmentations`, `install`; host lists current `help`, `journal`, `save`, `load`, `reset`, `exit`. Commands that do not exist are never advertised.
  - guide entries carry legacy capability IDs in `requiredUnlockIds`; query returns entries whose required unlocks are all effective (or all for Freeplay); legacy ordering (status → host → scan → analyze → connect → root → operations → files → scripts → expansion → cloud → factions → system, plus retained hardware) is preserved.
- Old hardcoded journal/init prose now lives in `Content/narrative.json`; remove hardcoded guide strings from C#.

### 5.9 Legacy event/dialogue content details

- Dialogue entries retain all old IDs and structure:
  - topics require milestones/dialogue completion/discoveries as authored; requirement-free topics `topic.what-are-you`, `topic.what-am-i` are always available once the channel is available;
  - nodes carry all legacy text; additions evaluate conditions (e.g. `baseline-why` on `dialogueChoiceRecorded(scene.baseline, why)`);
  - scenes `scene.baseline`, `scene.selection`, `scene.objective` have their pending notices and requirements; `scene.objective` requires any two of the four activity milestones; completed scenes replay with committed choices.
- Old discovery messages are logged on first player-facing file read in Tutorial; failed/editor/internal reads do not record discoveries; files remain readable; optional classification preserved as metadata.
- Old event messages keep legacy placeholders/text; only stale command tokens in harvested prose are adapted to current surfaces per §5.8.

## 6. Architecture and ownership

- **Core** owns content records/validation (`Content/`), formulas, mutation handlers, narrative/dialogue runtime, condition evaluation, C# event rules, capability checks and snapshot shapes. New formulas/records stay free of WPF, I/O and Roslyn; handlers remain synchronous, loop-owned and validate before mutation. Rule matching runs on the loop (§5.2) and remains event-payload-only; `CanApply`/condition evaluation checks state with structural read-only contexts.
- **Core runtime** owns fresh-run bootstrap (initial unlocks/init entry), prestige reset/carry, mode handling and snapshot capture/restore. Unlock sets stay in `ChronicleState`; programs grant permanent unlocks through program effects; capabilities are metadata + flat unlock IDs, not a resurrected generic capability engine.
- **Scripting** checks capability availability at the adapter boundary for non-command API calls/queries; command-based calls rely on Core handler gates; System actor bypass is preserved, player actors are restricted.
- **Presentation** owns strict `ContentLoader` DTO mapping/validation for the extended records, terminal commands/completions (`train`, `company` careers, faction work kinds, program effect display, `system` replacing `dialogue`, unlock-gated visibility), new-game creation from the terminal and Settings (§5.3.2), and existing Enhanced surfaces (six-skill stats, activity headings/details, journal guide). Presentation does not mutate Core state; `ContentLoader` remains the sole content adapter and fails fast on invalid content.
- **Content** remains authoritative JSON under `Content/` with manifest `formatVersion` 4 (Stage 1) then 5 (Stage 2); no in-code defaults are introduced. `Scripts/` conversion helper is optional build-time tooling; generated JSON is checked in.

## 7. Dependencies and migration

- No new production project references or packages.
- Content format is intentionally breaking at Stage 1 (`formatVersion` 4) and Stage 2 (`formatVersion` 5); old manifest formats and old pack shapes are rejected, not shimmed.
- Save format is breaking at Stage 1 (version 13) and Stage 2 (version 14); earlier saves remain unsupported and no old-save importer is added.
- Existing current starter content/tests are updated/replaced as each stage lands; temporary Stage 1 current narrative remains until Stage 2 replaces it. Old `v0.8.5` files are not read at runtime.
- Retained hardware/interface content continues to work through both stages: hardware command is driven by `unlocks.hardware-command`; `interface` availability/presentation unlock stays hardware-derived and is not gated by old capabilities.

## 8. Implementation phases

### Stage 1 — world and systems

1. **Schemas, skills, balance and augmentations**
   - Extend content records/DTOs/loader/validation for six skills, old balance keys, legacy augmentation modifiers, facilities/courses kinds, companies/careers/ranks, legacy crimes, extended requirements, network files and manifest v4.
   - Update `SkillIds`, `SkillFormulas`, `AugmentationModifiers`, `BalanceConfig`, formulas and views to six skills and legacy modifiers.
2. **Activity/company/crime/faction/program runtime**
   - Add Training target/command surface; company careers/per-company employment/weighted work formulas/commands; crime difficulty/weights formulas; faction requirements/work kinds/formulas/invitation evaluation; program `GrantUnlockEffect` and `action.nuke` gating.
   - Update snapshot to version 13, prestige/reset and queries/views; expose via terminal and Enhanced presentation.
3. **Pack conversion and legacy-world loading**
   - Convert old `network.json`, `balance.json`, `programs.json`, `factions.json`, `augmentations.json`, `activities.json` and seed files into the new format, retaining hardware bundle/home files and current temporary narrative; add reproducible conversion helper if used.
   - Add Core/Presentation tests, update existing tests/docs.

### Stage 2 — narrative, dialogue and progression

1. **Narrative content schema and migration**
   - Extend narrative records/loader/validation for entries, discoveries, unlock metadata (`initiallyAvailable`), legacy dialogue shape (kind/act/category/pendingNotice/requirements/nodes/additions/terminal replies), conditions, and journal guide content; bump manifest to 5.
   - Replace non-hardware current narrative content with old events/discoveries/dialogue/guide content plus harvested initialization/journal prose adapted per §5.8; convert old capability metadata to unlocks and old progression rules to C# rule tables.
2. **Events, rules, capability gating and Freeplay**
   - Move rule application onto the loop, add `StatusInspected`/`ScriptStarted` events/commands, template rendering support, 15 milestone rules, 13 narrative event rules, rule ordering/one-shot lifetime behavior, scene eligibility/queueing and harvested init bootstrapping.
   - Implement `ProgressionMode`, the `reset` command and Settings new-game buttons, Freeplay unlock-all/suppression, capability gating on handlers/terminal/Scripting adapter with legacy mapping, and retained hardware unlock independence.
3. **Dialogue runtime, system command and persistence**
   - Implement legacy condition evaluator, tentative conversation queries/resolution, atomic completion/choice sets, pending scene lifecycle/announcements, `system` terminal command/completions and presentation updates; retire `dialogue`.
   - Update snapshot to version 14 with mode/pending/ordered choices validation and prestige/save/load behaviour.
4. **Verification and docs**
   - Update Core/Content/Presentation tests, add parity and gating matrix tests, update owning docs.

## 9. Acceptance criteria

### Stage 1

- [ ] The checked-in old pack loads through strict `ContentLoader` (manifest v4) with all 50 servers, 68 links, retained/seed files, 76 old balance values + `analyzeDurationSeconds` and `startingMoney`, 6 skills, 25 augmentations/23 effect kinds, 4 facilities/8 courses (kinds), 3 companies/6 careers/30 ranks, 6 crimes, 8 factions and 7 programs.
- [ ] Only `home` starts rooted; all 50 server stats/ports/links match old content; hardware bundle and home starter files remain available.
- [ ] A new game and a post-prestige run start with $1,000; a restored save keeps its money.
- [ ] Six-skill levels/XP, per-skill modifiers and legacy balance/augmentation formulas reproduce legacy outcomes for hack chance/amount/duration/grow/weaken/backdoor/XP, botnet, class, company salary/weighted reputation/XP, crime chance/money/XP, and faction reputation/XP; `hackTimeMultiplier=5` is active.
- [ ] `study`/`train` split by facility/course kind, tuition/multipliers and target persistence match legacy rules; `ActivityTarget.Training` round-trips snapshot/restore.
- [ ] Companies support careers, per-company employment, legacy salary/reputation/weighted/floor formulas, automatic promotion and career selection via `company apply/work`; multiple company jobs and prestige reset work.
- [ ] Crime formulas use difficulty/success weights/divisor and old failure factor/modifiers; all 6 old crimes are playable and query/display computed success/failure XP.
- [ ] All 8 factions use extended requirements (backdoored hostnames, company reputation map, six skills, money, augmentations), enemies, invitations on eligibility changes, and hacking/field/security work commands/formulas; old work lists are exposed.
- [ ] Program effects restore all 7 old programs, grant permanent unlocks on purchase, open ports through owned programs, and gate `nuke` on `action.nuke`; prestige preserves programs/permanent unlocks.
- [ ] Snapshot version 13 validates/restores six skills, career employment, training target and program unlocks; versions ≤12 are rejected; prestige preserves permanent state and clears run state.
- [ ] Terminal/Enhanced surfaces display/operate six skills, training, careers, faction work kinds, old programs and retained hardware/interface; Stage 1 current narrative still loads.

### Stage 2

- [ ] `narrative.json` contains legacy entries/13 events/init, 3 discoveries, 10 dialogue entries (7 topics/3 scenes/nodes/replies/additions/requirements/pending notices), 39 capability unlocks + retained hardware unlock, harvested guide entries, and retained hardware bundle; `dialogue`/old current narrative IDs are gone.
- [ ] All 15 milestone rules trigger once per Tutorial run on the correct events/filters, grant exact legacy capabilities, and skip/reject failed actions, repeats and Freeplay.
- [ ] All 13 narrative event rules render legacy templates (including all legacy placeholders) into run-lifetime entries once per Tutorial run; initialization and discoveries behave once; Freeplay records discoveries without tutorial messages and emits no tutorial entries/scenes.
- [ ] 39 capability gates map onto current terminal/Core/Scripting surfaces per §5.4; locked commands are unknown/hidden, Core and scripting cannot bypass, System actor bypass remains, and retained hardware/interface behaviour is unaffected; Freeplay has all authored unlocks.
- [ ] Dialogue conditions evaluate all supported legacy condition kinds on loop with validation; topics/scenes availability, tentative resolution, conditional additions, terminal replies, atomic completion/choices, scene announcements, replay, abandon semantics, save/load and prestige behaviour match the specification.
- [ ] `system` terminal command (list/open/reply/close, completion/help, unlock gating) replaces `dialogue`; pending notice and narrative messages surface through current terminal/Enhanced journal; tentative paths are never persisted or mutate state.
- [ ] Snapshot version 14 persists/validates mode, pending scenes/announced state and ordered choice sets; restore emits no events; prestige preserves permanent entries/choices/discoveries and resets run-scoped milestones/unlocks/pending scenes; Tutorial/Freeplay modes persist and prestige keeps mode.
- [ ] Settings shows the current mode and starts a new Tutorial or Freeplay game after confirmation; cancel and creation failure leave the current game unchanged; scripts are cancelled and nothing carries over.
- [ ] `reset tutorial|freeplay` warns without `--confirm` and starts the chosen mode with it; it works in Classic on a fresh Tutorial game, and scripts cannot invoke it.
- [ ] A grant from a rule is in effect when the triggering command completes; a first script can immediately call the APIs it unlocks.
- [ ] A scripted fresh Tutorial run can progress from `status` to the first script.
- [ ] Harvested initialization message and journal guide entries match legacy prose with command names adapted to current surfaces; no guide advertises nonexistent commands; old process guide entries are omitted.
- [ ] Strict `ContentLoader` fails fast on malformed/unknown/missing fields and invalid references; old v0.8.5 files are not loadable at runtime; manifest v5 and snapshot v14 are current; tests cover content/validation/formulas/rules/conditions/dialogue/gating/snapshot/presentation.

## 10. Verification and documentation

- Run from repository root:
  ```powershell
  dotnet restore NullByte.slnx
  dotnet build NullByte.slnx
  dotnet test NullByte.slnx
  dotnet format NullByte.slnx --verify-no-changes --severity warn
  ```
- Add/update tests in `NullByte.Core.Tests`, `NullByte.Presentation.Tests` (content loading/fixtures) and any owning test projects; include golden counts/values from `v0.8.5`, legacy formula parity cases, rule trigger/idempotency cases, dialogue condition/path/replay/abandon cases, capability-gating matrix across actors/modes, snapshot validation/round-trip/prestige cases and terminal/Enhanced presentation behavior, new-game and `reset` confirm/cancel/replace cases and rule-ordering cases.
- Update living docs when each stage lands: `Docs/GAMEPLAY.md` (content/systems/formulas/progression/dialogue), `Docs/ARCHITECTURE.md` (content model, rules, conditions, persistence versions, unlock gating), `Docs/DEVELOPMENT.md` (content format/tooling/testing), `Docs/WPF.md` (terminal/Enhanced surface changes where applicable). Do not add stale duplicate specs; this spec remains the design record.

## 11. Open questions and risks

- **Network-map tool capability:** `tool.network-map` has no current map surface; it is retained as metadata/unlock from the `network-map` program and does not create a map page in this effort.
- **Legacy-only capabilities:** `scripts.inspect`, `scripts.control` (and any old commands without a current equivalent) remain unlock metadata and milestone grants only; no new process commands are invented and their guide entries are omitted per §5.8.
- **Script-started payload:** until script RAM costing/thread arguments exist, `ScriptStarted`/`script-started` narrative event reports `threads = 1` and `ramCost = 0`; the legacy message template still requires these values. Revisit when scripting accounts RAM.
- **Botnet cost modifier:** old code divided by the `botnetCost` multiplier while the authored content/description treats `0.9` as a discount; this spec adopts multiplicative discount semantics and records the discrepancy for review.
- **Content source harvesting:** initialization/journal prose comes from preserved repository history (`NarrativeContentCatalog.Default` and `GetJournalGuideQuery`), not the checked-in `v0.8.5` `Content/` JSON; exact harvested text should be reviewed against current command surfaces before landing Stage 2.
