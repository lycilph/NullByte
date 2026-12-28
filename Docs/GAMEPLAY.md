# NullByte Gameplay, Progression and Narrative

**Status:** Implemented Stages 1 and 2 of `Specs/LEGACY_CONTENT_MIGRATION.md`. The checked-in `v0.8.5` content pack is authoritative for the world, systems, narrative, dialogue, milestones, unlock gating and journal guidance.

## Modes and fresh runs

- **Tutorial** (default) and **Freeplay** are chosen when a run is created, cannot change during the run, and persist across save/load and prestige. `ProgressionMode` is part of `GameSetup`, `GameState`, `GameView` and snapshot version 14.
- Every fresh run starts with `startingMoney` (`1000` in the authored balance). A restored save keeps its saved money.
- Tutorial bootstrap grants every unlock definition with `initiallyAvailable: true` (`player.inspect` only) as a run unlock and logs the harvested `system.initialization` narrative entry once. Freeplay bootstrap grants every authored gameplay unlock ID as a run unlock, skips tutorial milestones/events/scenes and suppresses initialization and tutorial messages.
- Freeplay removes capability gates only: money, skill requirements, opened-port program ownership and hardware/presentation requirements are unchanged. Program purchases still grant permanent unlocks without duplicate `UnlockGranted` events when already effective. Discoveries are recorded permanently without tutorial discovery messages.

## World and systems

- The authored pack contains 50 servers, 68 undirected links and seeded files: retained home files (`readme.txt`, `notes/boot.txt`, `scripts/hello.cs`), `n00dles` `advert/new-cyberdeck.msg` and the three discovery files. Server IDs are deterministic `SHA-256(lowercase(trimmed hostname))` first 16 bytes as GUID; only `home` starts rooted.
- Six skills (`hacking`, `strength`, `defense`, `dexterity`, `agility`, `charisma`) share logarithmic level/XP formulas, per-skill balance multipliers and augmentation modifiers. `SkillLevelGained` fires for any skill when effective level changes.
- Balance JSON holds all legacy values plus `analyzeDurationSeconds` (`2.0`) and `startingMoney` (`1000`). Legacy formulas cover hack chance/amount/duration/XP, grow/weaken/backdoor, analyze, botnet, courses, company salary/weighted reputation/XP/promotion, crimes and faction work.
- Activities: 4 facilities (2 university, 2 gym), 8 courses (kind-matched facilities), 3 companies with 2 careers and 5 ranks each (30 ranks), 6 crimes, 8 factions with extended requirements (skills map, money, installed augmentations, backdoored hostnames, company reputation map), enemies and work kinds (`Hacking`, `Field`, `Security`) with legacy weighted formulas. Crimes repeat by default; a single-attempt crime (`Repeat = false`, used by scripts) stops with `ActivityStopped` reason `Completed` after one attempt. Active activity state, views and snapshots track repeat mode plus attempt/success counters.
- Script-oriented Core commands keep terminal/UI defaults: server actions and port actions can target an explicit discovered hostname without moving the player; targeted filesystem operations use root-relative virtual paths, list/read without discovery events, create missing parent directories on write/move, preserve paths and overwrite on cross-server copy, and emit standard file mutation events; sleep is a game-time timed operation that respects pause, speed, cancellation and owned-operation cleanup.
- Programs: 7 legacy programs restore `network-map` (`tool.network-map`), port openers (`port.ssh`/`ftp`/`smtp`/`http`/`sql` + open-port effect) and `nuke` (`action.nuke`, $100). Program purchase validates, charges once, records permanent ownership, emits `ProgramPurchased`, applies declared effects and grants each new unlock permanently emitting `UnlockGranted` only when not already effective. `openport` requires an owned opener; `nuke` requires `server.root-access` and `action.nuke`.
- 25 augmentations cover all 23 legacy modifier kinds and feed all owning formulas; prestige installs queued augmentations, converts faction reputation to favor, preserves permanent state and starts a fresh run in the same mode.
- Hardware retains `kestrel-ix` ($250,000, permanent, unlocks `presentation.enhanced-interface`) and `unlocks.hardware-command`; hardware/interface behavior is retained across migration and independent of old capability gates.

## Capability unlocks and gating

- `UnlockIds` declares the flat legacy capability IDs plus retained `unlocks.hardware-command`. `ChronicleState` stores permanent and run unlock sets; program grants are permanent, initial/tutorial milestone grants are run-scoped, and Freeplay seeds every authored unlock ID for the run.
- Terminal and Core gating map legacy capabilities onto current surfaces:

| Surface | Required unlock(s) |
|---|---|
| `status` | `player.inspect` (emits `StatusInspected`) |
| `help`, `journal`, `journal guide`, `guide`, `save`, `load`, `exit`, `programs` | `host.controls` |
| `scan` | `network.scan` |
| `analyze` | `network.analyze` |
| `connect`, `home` | `network.connect` |
| `nuke` | `server.root-access` and `action.nuke` |
| `openport` | `server.root-access` plus owned port-opening program |
| `backdoor` | `server.backdoor` |
| `hack`, `grow`, `weaken` | `server.operations` |
| `ls`, `cd`, `pwd` | `files.navigation` |
| `cat` | `files.read` |
| `write`, `mkdir`, `rm` | `files.manage` |
| `run` | `scripts.execute` |
| `botnet` / `buy` / `upgrade` | `botnet.inspect` / `botnet.purchase` / `botnet.upgrade` |
| `cloud` / `buy` / `upgrade`/`rename` | `cloud.inspect` / `cloud.purchase` / `cloud.manage` |
| `study`, `train` | `activities.learn` |
| `company` | `activities.work` |
| `crime` | `activities.crime` |
| `activity`, `focus`, `stop` | `activities.manage` |
| `factions` / `factions join`/`work` | `factions.inspect` / `factions.manage` |
| `augmentations` / `buy` | `augmentations.inspect` / `augmentations.purchase` |
| `install` | `prestige.install` |
| `system` and dialogue commands | `system.dialog` |
| `hardware`, `interface` | retained hardware unlock / presentation rules |
| `reset` | never gated |

- Locked terminal commands are omitted from help/completion and rejected as unknown when typed. Core command handlers are gated before mutation for Terminal/Ui/Script/Integration actors with `unlock-required`; `Actor.System` and internal loop operations bypass gates. Script API non-command calls check capabilities at the adapter (`GetPlayerAsync` requires `player.profile`, botnet state requires `botnet.inspect`) and throw `ScriptApiException` with the rejection code; command-based script calls inherit Core gates.
- `GetJournalGuideQuery` returns guide entries whose legacy required unlocks are all effective (or all in Freeplay) in authored legacy order. `status` success emits `RecordStatusInspectedCommand`/`StatusInspected`; `ScriptHost` awaits `RecordScriptStartedCommand`/`ScriptStarted` (hostname/filename, `threads=1`, `ramCost=0`) before script code runs.

## Rules, milestones, events and rendering

- Rules run synchronously on the game-owner loop after every successful command and every simulation step, before the result completes and before publication. Events emitted by rule effects are appended after their trigger in the same publication. Rejected/failed commands trigger no rules; one-shot rules record completion before effects; reloading/restoring emits no events.
- `EventRules` contains:
  1. 15 Tutorial milestone rules (run lifetime, skipped in Freeplay, old milestone IDs) granting exact legacy capabilities in order:
     - `tutorial.status.used` on `StatusInspected` → `host.controls`, `network.scan`, `player.profile`;
     - `tutorial.network.first-scan` on `ServersDiscovered` → `network.analyze`;
     - `tutorial.network.first-analysis` on `AnalyzeCompleted` → `network.connect`, `network.inspect`;
     - `tutorial.network.first-connection` on `ServerConnected` → `server.root-access`;
     - `tutorial.network.first-root` on `RootAccessGranted` → `server.operations`, `server.backdoor`;
     - `tutorial.network.first-hack` on successful `HackCompleted` → `files.navigation`, `files.read`, `files.manage`;
     - `tutorial.files.first-created` on non-directory `FileCreated` → `scripts.execute`;
     - `tutorial.expansion.first-script` on `ScriptStarted` → `scripts.inspect`, `scripts.control`, `botnet.inspect`, `botnet.purchase`, `botnet.upgrade`, `activities.learn`, `activities.work`, `activities.crime`, `activities.manage`, `system.dialog`;
     - `tutorial.expansion.first-botnet-node` on `BotnetNodePurchased` → `cloud.inspect`, `cloud.purchase`, `cloud.manage`;
     - `tutorial.expansion.first-cloud-server` on `CloudServerPurchased` → no grants;
     - `tutorial.activities.first-study`/`first-training`/`first-work` on matching `ActivityStarted` targets → no grants;
     - `tutorial.activities.first-crime` on successful `CrimeCompleted` → no grants;
     - `tutorial.expansion.first-backdoor` on `BackdoorCompleted` → `factions.inspect`, `factions.manage`, `augmentations.inspect`, `augmentations.purchase`, `prestige.install`.
  2. 13 Tutorial narrative event rules (run lifetime, skipped in Freeplay) logging legacy messages: `system.host-controls`, `system.network-discovered` (`{hostnames}` comma-joined), `system.network-analyzed`, `system.network-connected`, `system.root-access`, `system.first-external-action` (successful hack only, `{targetHostname}`, `{moneyTransferred}`), `system.backdoor-installed`, `system.cloud-server-purchased`, `system.file-created` (non-directory only, `{filename}`, `{path}`, `{hostname}`), `system.botnet-node-purchased` (`{nodeIndex}`, `{cost}`), `system.activity-started` (Study/Training/Work only; no faction work or crime, `{kindName}`, `{definitionId}`), `system.crime-completed` (success only, `{crimeId}`, `{reward}`), `system.script-started` (`{filename}`, `{hostname}`, `{threads}`, `{ramCost}`).
  3. Retained permanent hardware rules `rules.read-hardware-advert` and `rules.hardware-purchased`.
  4. Repeatable run rule `rules.evaluate-faction-invitations` for relevant skill/money/hack/augmentation/prestige/company/crime events.
- Rule effects apply in order (unlock grants before the milestone/narrative message), then scene eligibility evaluation queues/announces newly eligible scenes (notice emitted once and `Announced` stored).
- `TemplateRenderer` renders all legacy placeholders into exact legacy wording; unknown placeholders are preserved. The harvested `system.initialization` and journal guide prose live in `Content/narrative.json`; guides retained from `v0.8.5` are adapted to current commands and omit process inspection/control guides.

## Discoveries, narrative journal and dialogue

- Reading a discovery file through player-facing `ReadFileCommand` records its discovery permanently on first read (`DiscoveryRecorded`). In Tutorial it appends the legacy discovery message once; Freeplay records it without the tutorial message. Files remain readable, failed/query/internal reads never record discoveries.
- Narrative entries carry run or permanent lifetime and a `Seen` flag; `journal` lists entries and marks them seen. `GetJournalGuideQuery` filters authored guide entries by effective unlocks.
- Narrative conditions are constrained content records (`allOf`, `anyOf`, `not`, `milestoneCompleted`, `dialogueEntryCompleted`, `dialogueChoiceRecorded`, `discoveryRead`, `capabilityAvailable`, `programOwned`) validated against known content and milestone IDs; evaluated read-only on the loop, never used by rule matchers.
- Dialogue content restores all 10 legacy entries (7 topics, 3 scenes) with kind/act/category/title/root, optional requirements/pending notice, conditional node additions, reply next nodes (null = terminal reply) and terminal nodes.
- Topics are available when requirements hold (requirement-free topics always), can be asked repeatedly; completion records permanent completion and replaces the committed reply path. Scenes queue only in Tutorial when requirements hold, emit a pending notice once, remain run-scoped until completed, and replay their committed path once completed. Pending scenes and their `Announced` state persist in snapshots; prestige clears pending scenes so uncompleted scenes can queue again while completed entries/paths/discoveries persist.
- `GetDialogueConversationQuery` resolves a tentative reply path without mutating, returning current node text, evaluated additions, reply options or terminal completion. `CompleteDialogueEntryCommand` validates availability and the full complete path before atomically recording completion/path, removing pending state and emitting `DialogueEntryCompleted`. Invalid/abandoned paths mutate nothing.
- Terminal `system` command replaces `dialogue`, gated by `system.dialog`:
  - `system` lists pending scenes, available topics and completed `[replay]` entries;
  - `system <entry>` opens a topic/pending scene at its root or a completed entry (completed scenes replay committed path; topics start a new tentative path), discarding any unfinished path;
  - `system reply <reply>` follows the active path, shows the next node/additions/replies and atomically completes when terminal;
  - `system close` abandons the active tentative conversation;
  - completion offers entry IDs (plus active `reply`/`close`); reply completion offers current node reply IDs. The tentative path is terminal-session presentation state only and is discarded by load/session replacement.

## Reset, new game and persistence

- Terminal `reset tutorial|freeplay` without `--confirm` prints a warning describing lost progress and autosave overwrite; with `--confirm` starts a new game in that mode. Missing/unknown arguments print usage. `reset` is ungated, in help/completion, and unavailable to scripts.
- Settings (Enhanced) shows the current mode and "New Tutorial game"/"New Freeplay game" buttons; choosing one requires on-page Confirm/Cancel and the same shared `INewGameService` operation as terminal reset. New game cancels scripts, creates a fresh runtime in the chosen mode, swaps through `IGameSession.Replace` serialized with save/load, leaves current game untouched on failure, carries nothing over, leaves manual save slots and autosave settings unchanged, refreshes views/journal/interface and falls back to Classic without hardware.
- Snapshot version `14` stores progression mode, all existing sections (including activity repeat mode and validated attempt/success counters), pending scenes with node and announced state, completed dialogue entries, and ordered committed reply paths per entry. Validation rejects prior versions, invalid mode, missing collections, unknown entries/nodes/replies/paths, incomplete/invalid/missing paths, duplicate/overlapping pending/completed entries, invalid activity counters and invalid announced state. Restore emits no events. Prestige preserves mode and permanent state (including completed entries/paths/discoveries) and resets run state (including pending scenes and run milestones/unlocks).

## Content schema

`Content/manifest.json` is format version `5`. `narrative.json` sections: `entries` (legacy event templates, initialization, retained hardware entries), `discoveries` (message template + hostname/path/optional classification), `dialogues` (legacy shape with conditions/additions), `unlocks` (legacy capability metadata with optional `initiallyAvailable` default false + hardware unlock), `journalGuideEntries`. Strict loader rejects missing/unknown fields, malformed conditions, dangling references and old formats. `Scripts/convert-legacy-content.ps1` reproduces the pack from tag `v0.8.5`; runtime never reads legacy files.

## Removed concepts

Generic fact pipelines, capability catalogs, narrative delivery queues/acknowledgement sets, off-thread rule service, old `dialogue` commands/queues, and old-save/content compatibility shims are not restored.
