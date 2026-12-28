# NullByte Gameplay, Progression and Narrative

**Status:** Implemented Stages 1 and 2 of `Specs/LEGACY_CONTENT_MIGRATION.md`. The checked-in `v0.8.5` content pack is authoritative for the world, systems, narrative, dialogue, milestones, unlock gating and journal guidance.

## Modes and fresh runs

- **Tutorial** (default) and **Freeplay** are chosen when a run is created, cannot change during the run, and persist across save/load and prestige. `ProgressionMode` is part of `GameSetup`, `GameState`, `GameView` and snapshot version 15.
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
| `mem`, `free`, `ps` | `scripts.inspect` |
| `kill`, `killall` | `scripts.control` |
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

- Locked terminal commands are omitted from help/completion and rejected as unknown when typed. Core command handlers are gated before mutation for Terminal/Ui/Script/Integration actors with `unlock-required`; `Actor.System` and internal loop operations bypass gates. Script API non-command reads and runtime checks enforce capabilities at the adapter (`player.profile`, `network.inspect`, `scripts.inspect`, `scripts.control`, `scripts.execute`, `files.read`/`files.manage`, `botnet.inspect`, `cloud.inspect`, `activities.manage`/specific activity start, `factions.inspect`, `augmentations.inspect`) and throw `ScriptApiException("unlock-required", ...)`; command-based script calls inherit Core gates and map Core rejection codes to `ScriptApiException`.
- `GetJournalGuideQuery` returns guide entries whose legacy required unlocks are all effective (or all in Freeplay) in authored legacy order. `status` success emits `RecordStatusInspectedCommand`/`StatusInspected`; file-backed scripts use `StartScriptProcessCommand`, which emits `ScriptStarted` with the new PID before code runs so first-script tutorial unlocks are effective for the script's first API call. Ephemeral source runs use `RecordScriptStartedCommand`/`ScriptStarted` with `threads = 1`, `ramCost = 0` and no process record.

## Scripting runtime and ScriptApi

- Scripts are C# files on virtual servers compiled with `#include` resolution, analyzers, static RAM measurement and content-addressed caching (see `Docs/ARCHITECTURE.md`). A file-backed launch compiles/measures off-loop, reserves `static per-thread RAM × threads` on the host server through Core, and runs with a Core process record (`PID`, host, filename, args, threads, total RAM, state, ancestor PIDs, storage identity) and `Actor.Script("process-<pid>")`. `nb.Args` exposes launch arguments read-only. A script's host is the default target for server/files/network/process APIs; explicit hostnames are trimmed, resolved case-insensitively among discovered servers, and never move the player's current server/directory. Timed server actions reject `threads < 1` with `invalid-threads` and use `max(requested, launch threads)`.
- `nb.Server` provides timed hack/grow/weaken/backdoor waits, nuke/open-port commands, and read-only server money/security/level/ports/RAM/root/used-RAM queries. `nb.Network.ScanAsync` returns discovered connected hostnames in case-insensitive order without new discoveries and `ConnectAsync` moves the player through the existing connect command. `nb.Files` lists all files recursively and sorted, reads content or null, creates parent directories on write, deletes files, moves/renames with missing destination parents, and copies files across discovered servers overwriting destinations; boolean operations return false for known file rejections and mutations emit file events without recording reads/discoveries. `nb.Player` exposes money and all six skills.
- `nb.Botnet` and `nb.Cloud` restore read/action surfaces with result DTOs: botnet purchases/upgrades report failure results (reads require `botnet.inspect`, missing node stats throw `index-out-of-range`); cloud reads/build-actions report costs/servers/actions (unsupported tier throws `invalid-ram-tier`, actions return failure results, used RAM is shown only with `scripts.inspect` and is 0 otherwise).
- `nb.Activities` starts work/study/training/crime in background mode only, choosing the cheapest eligible facility when omitted; stopping returns false when idle; status reports kind (`study`/`train`/`work`/`crime`), description, background flag, elapsed, net money, total experience and attempt/success counts; company, career, crime and skill names match catalogue IDs or display names case-insensitively. `CrimeAsync` starts one attempt (`Repeat = false`) and waits on game-time `CrimeCompleted`/`ActivityStopped` events for completion or stop, returning started/completed/succeeded/chance/money/experience/message/code without wall-clock polling. `nb.Factions` and `nb.Augmentations` are read-only reports with old DTOs, matching names case-insensitively; augmentation effect keys are lower camel-case `AugmentationModifier` names.
- `nb.Process` launches files on the process host (`RunAsync`) or an explicit host (`ExecAsync`) with inherited parent thread minimum and ancestor PIDs, lists running processes (`PsAsync`), cancels processes (`Kill`/`KillAll`), checks running files and measures per-thread RAM; launch failures return 0 and capability failures throw `unlock-required`. `nb.Storage` is a synchronous process-local `IDictionary<string, object?>` backed by Core storage commands/queries for file-backed scripts and a throwaway normalized dictionary for ephemeral runs; values normalize/deep-clone null/string/bool/integral/finite real/list/map values up to depth 32, rejecting invalid keys/values/cycles/depth with `invalid-storage-key`/`invalid-storage-value`, and are discarded when the process is no longer running. `nb.Print` writes one output line per call; `nb.SleepAsync` runs a cancellable game-time sleep operation.
- Process lifecycle: `StartScriptProcessCommand` validates capability, host existence/discovery, root access, file, arguments, threads, RAM metadata and available RAM before allocating a PID or reservation and emitting `ScriptStarted`. Killing a process marks it `Killed` immediately, emits `ScriptKillRequested`, holds RAM until execution cleanup completes, cancels owned operations and never emits completion/failure output. Prestige clears script state and cancels local executions while keeping the session-local PID sequence monotonic; normal completion/failure also cancels owned operations before releasing RAM. Runtime notifications (started/output/failed/canceled/restart-attempted) are published through an Rx observable for presentation.
- Script persistence: saving captures only running top-level processes (host server, normalized filename, arguments, threads, storage identity and process storage values); child processes of another running process and completed/failed/killed processes are not captured. Restoring a save validates the required script section without emitting events and turns saved launch records into pending restarts rather than live processes. After startup restore or manual load-and-replace, the runtime claims pending restarts once against the now-active session and attempts each from the top with a fresh PID and restored storage; missing host/file/root, compile failure or insufficient RAM skips that record with a restart-attempt notice without blocking other records or the load. Manual save leaves scripts running; manual load cancels and awaits current scripts before swapping, then restarts saved scripts; new game and prestige clear script state and never restart scripts. Stored values round-trip through strict tagged JSON preserving null/bool/int32/int64/real/text/list/map; unknown or malformed persisted values reject the save.
- Terminal script commands (hidden from help/completion and rejected as unknown while locked): `run <filename> [-t <threads>] [args...]` resolves the normalized path relative to the player's current directory on the current server, accepts `-t` only immediately after the filename with a positive integer thread count, starts a file-backed process, and prints `Running <path> (PID <pid>).` on success or the failure/diagnostics on error; warnings are reported alongside successful starts. `mem <filename> [-t <threads>]` measures static per-thread RAM (including includes) scaled by the thread count without launching, printing diagnostics on failure. `free` prints total, used and available RAM with used percentage for the current server from Core reservations; `ps` lists running processes on the current server with filename, PID, threads, state and args or reports none running; `kill <pid>` validates a non-negative integer PID and prints the termination outcome; `killall` terminates every running script and prints the killed count. `run` and `mem` complete script files, and `kill` completes active PIDs. Runtime output lines are forwarded to the terminal transcript; start, diagnostic, failure and cancellation entries carry the process identity, and output ordering per process follows publication order. Exit, load, new game and augmentation installation suspend and await script cleanup before continuing; manual load and startup restore then restart saved running scripts against the new active session, while new game and prestige never restart scripts.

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

## Terminal file management

- `mv <source> <destination>` moves or renames a file or directory. Existing destinations, moves into the source tree and moves of the working directory or its ancestors are rejected. Missing destination parents are created.
- `copy <source> <destination>` and `cp` copy a file locally. An existing destination directory retains the source filename. Existing destination files are rejected.
- `scp <file...> <hostname>` copies files to a discovered server, preserving their root-relative paths and overwriting destination files. All paths and destinations are validated before copying.
- `rmdir <path>` deletes an empty directory. Files, root and nonempty directories are rejected. These commands require `files.manage` in Tutorial mode and resolve paths relative to the working directory unless prefixed with `/`.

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
- Snapshot version `15` stores progression mode, all existing sections (including activity repeat mode and validated attempt/success counters), pending scenes with node and announced state, completed dialogue entries, ordered committed reply paths per entry, and the required `Scripts` section of running top-level launch records and their tagged storage values. Validation rejects prior versions (including version `14`), invalid mode, missing collections or `Scripts`, unknown entries/nodes/replies/paths, incomplete/invalid/missing paths, duplicate/overlapping pending/completed entries, invalid activity counters, invalid announced state, and invalid script records/hosts/filenames/args/threads/storage IDs or malformed persisted storage values. Restore emits no events and turns saved script records into pending restarts. Prestige preserves mode and permanent state (including completed entries/paths/discoveries) and resets run state (including pending scenes, run milestones/unlocks and all script process/pending-restart state).

## Content schema

`Content/manifest.json` is format version `5`. `narrative.json` sections: `entries` (legacy event templates, initialization, retained hardware entries), `discoveries` (message template + hostname/path/optional classification), `dialogues` (legacy shape with conditions/additions), `unlocks` (legacy capability metadata with optional `initiallyAvailable` default false + hardware unlock), `journalGuideEntries`. Strict loader rejects missing/unknown fields, malformed conditions, dangling references and old formats. `Scripts/convert-legacy-content.ps1` reproduces the pack from tag `v0.8.5`; runtime never reads legacy files.

## Removed concepts

Generic fact pipelines, capability catalogs, narrative delivery queues/acknowledgement sets, off-thread rule service, old `dialogue` commands/queues, and old-save/content compatibility shims are not restored.
