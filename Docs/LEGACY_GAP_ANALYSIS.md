> **Historical record — point-in-time snapshot.** This comparison reflects the M9 baseline and is not maintained. Its remaining open items should be tracked in `ROADMAP.md` or the relevant living specification.

# Legacy Gap Analysis — `master` vs `Version0_8`

Comparison of the current WPF implementation (`master` at M9, `beacdc7`) against the preserved
console reference branch `Version0_8`. This is a point-in-time M9 baseline snapshot, not a status report for
the M8 feature work; M8 is now complete; consult `ROADMAP.md` for current milestone status. The retained M8 design record is historical. Verified by inventorying both trees (projects, content JSON entity counts, gameplay systems,
scripting surface, terminal commands, persistence schema, tooling).

> **Status note (docs consolidation):** This is a point-in-time snapshot at the M9 baseline (`beacdc7`). Its TL;DR bucket (1) — the M8 narrative/progression runtime missing — is superseded: M8 is complete (see `M8_SPECIFICATION.md` v1.1). Still-open items fold into `ROADMAP.md` when M10 reaches them; this file is then retired.

**TL;DR:** The core gameplay loop is fully ported (and content expanded: network 12→50 servers,
programs 1→7, factions/augmentations/activities verbatim). What remains missing falls into five
buckets, biggest first: (1) the entire M8 narrative/progression runtime, (2) scripting
persistence/language-service/editor integration, (3) a few gameplay deltas (faction donations,
automatic invitations, `openport all`), (4) terminal-command parity outside the network/file/script
groups, and (5) tooling/external integrations (M10).

## 1. Narrative & progression runtime (M8) — largest gap

Legacy had a complete system; master has only its *types and validators*:

- **Milestones & capabilities runtime:** legacy `NullByte.Content/progression/progression.json`
  (32 capabilities, 16 milestones, 13 systems, 64 relationships) gating every command
  (`scripts.execute`, `network.scan`, …) via `Domain/NarrativeState.HasCapability` and
  `ConsoleUI/Commands/CommandCapabilityMap.cs`. Master authors 7 placeholder capabilities
  (`Content/progression.json`: `"milestones": []`, `"systems": []`), has **no relationships
  model**, no milestone/capability state or evaluator in Domain/Core, and checks are direct
  program-ID tests (`Player.OwnsProgram(ProgramIds.*)`, network-map gate by `network-map` ID) —
  the deliberately temporary M7 substitute (`NullByte.Domain/Progression/ProgramIds.cs`:
  “Replaced by the M8 capability system”). `IFactsProcessor` exists with **no production
  implementation** and exactly **one fact type** (`Domain/Facts/HackCompletedFact.cs`).
- **Narrative content & delivery:** legacy `NullByte.Content/narrative/events.json` (16 events)
  and `discoveries.json` (3 discoveries seeded into the VFS by
  `World/InitialGameStateFactory.cs`, revealed on file read) — **no files, types, coordinator
  (`Core/Narrative/NarrativeCoordinator.cs`), `{placeholder}` templating, or delivery queue**
  (`ConsoleUI/NarrativeMessageQueue.cs`) on master.
- **SYSTEM dialogue:** legacy `Core/Narrative/Dialogue/*` (10 entries — 7 topics + 3 scenes,
  21 nodes, milestone/choice conditions) and the `system` command — **absent entirely**.
- **Journal/tutorial guide:** legacy `journal` command (`GetTutorialGuide()`, 13
  capability-derived entries) — absent; no guide page in Presentation either.
- **Capability-filtered help:** legacy `help` listed only commands whose capability was unlocked;
  master `Help` lists all 35 registered commands unconditionally.
- **Narrative save state:** legacy `NarrativeSave` (mode, unlocked capabilities, completed
  milestones, delivered messages, discovered discoveries, dialogue choices) — no corresponding
  fields in master's `GameSaveSnapshot`.

## 2. Scripting gaps

Ported faithfully (RamCost values identical for every ported member; base cost 1.6 GB both sides):
all root verbs (`Hack/Grow/Weaken/Backdoor/Nuke/OpenPort/Sleep/Print`), server inspectors,
`Scan`, process control (`Run/Exec/Ps/Kill/KillAll/ScriptRunning/GetScriptRam`), and the
`Files/Botnet/Cloud/Player/Activities/Factions/Augmentations` sub-APIs, plus `#include` libraries,
the security analyzer (NB1007–NB1009), the RAM analyzer, and terminal
`run/mem/free/ps/kill/killall`.

Missing or partial:

- **Script-process persistence (closed, DECISIONS ##48):** legacy saved running scripts
  (`ProcessSave{Filename,ServerId,Args,Threads}` in `SaveGame.Processes`, restarted from the top
  on load with RAM recomputed). Master now saves the same launch record per running process
  (`GameSaveSnapshot.ScriptProcesses`) and starts those scripts anew on load, except processes
  that a still-running script launched (restarting that script launches them again).
- **Language service:** legacy `NullByte.Scripting/LanguageService/ScriptLanguageService.cs`
  (Roslyn MEF: completion, hover, signature help, definition, `WarmUpAsync`, docs+RamCost in
  completions) — **absent entirely**. The WPF AvalonEdit editor has highlighting/find/replace
  only: no Run action, no diagnostics, no completion/hover/definition, no RAM display.
- **External editor:** legacy `NullByte.Editor` WebSocket server (`ws://127.0.0.1:8765/ws`,
  token auth, `~/.nullbyte/editor.json` connection file, JSON ops incl. `diagnose/complete/
  hover/signatureHelp/definition/run`) and the **`NullByte.vscode`** extension (25 files:
  `nullbyte:` virtual FS, run/getRamCost commands, providers, grammar) — both **missing**
  (the folder is not even tracked on master; its CI job was removed).
- **Compiler details:** no PortablePdb symbols emitted (legacy emitted assembly+symbols);
  compiler warnings are returned as structured diagnostics on successful compiles
  (`Info` severity gone);
  no compiler `WarmUpAsync`; compiler/service/runner types are `internal` now (legacy public
  `IScriptCompiler`/`IScript`/`IScriptOperations` interfaces gone).
- **Process listing semantics:** legacy `ps`/`ScriptRunning` saw all *retained* processes
  (incl. Completed/Killed, prune-on-next-start); master lists live processes only.
- **Cloud upgrade target tier:** legacy `Upgrade(host, ram)` accepted any higher tier; master
  upgrades to the next tier only.
- **Result DTO fields dropped** (deliberate throw-with-code model): `FailureMessage`,
  `ExperienceGained`, `SecurityIncrease`, `Duration` on hack/grow/weaken results; port
  `Name`/`Number`; activity `Reputation` and per-skill experience in status (collapsed to totals).
- **Capability gating:** legacy `NullByteApi.Require(...)` checked narrative capabilities
  (`scripts.execute`, `server.operations`, …) on every call; master has no equivalent
  (M8-dependent). Replaced in part by `ScriptRestrictedActorPolicy` (DECISIONS ##45).

Deliberate deviations that are **not** gaps: async-suffix API routed through Core
commands/queries as `Actor.Script(id)`; money `double`→`decimal`; explicit `threads` parameter
acting as a launch-thread minimum; empty hostname = process host server (legacy) with
current-server fallback only for host-less showcase runs; new members `BackdoorAsync`,
`Files.ReadAsync/WriteAsync`, `Player.GetSkillsAsync`.

## 3. Gameplay deltas

Implemented (ported, mostly as Domain mechanics + Core handlers): player money/skills (6 skills,
XP→level curves), network/scanning/analyze/connect/home, hack/grow/weaken/backdoor, single-port
opening, botnet, cloud servers (difference below), VFS/files/paths/working directory,
study/train/work/crime with focus/background modes, factions (invite/join/work), augmentations
(queue/effects/pricing), prestige (fresh run + queue install + favor conversion + program/home-file
carry-over), saves/autosave/slots.

Missing or partial:

- **Faction donations:** legacy `FactionService.Donate` (favor ≥ 150 gate, $1M per reputation,
  `faction donate` command) — **entirely absent**; its balance keys
  (`donationFavorRequirement`, `donationMoneyPerReputation`) were dropped from `balance.json`.
- **Automatic faction invitations:** legacy `FactionSystem` re-evaluated every 2 s; master only
  evaluates when the WPF Factions page loads (`FactionsPageViewModel` submits
  `EvaluateFactionInvitationsCommand`). Joining no longer withdraws enemy invitations (the join
  handler blocks enemy-joined instead).
- **`openport all`:** legacy `OpenAvailablePorts` batched all supported ports; master has only
  single-port opening (per-program terminal commands / `OpenPortAsync`).
- **Analyze duration:** legacy used `BalanceConfig.AnalyzeDuration`; master hardcodes 2 s.
- **`cores` formula parameter** on grow/weaken amounts was dropped (threads retained, capped at
  1024 in Core handlers).
- **Domain server RAM allocation** (`Server.AllocateRam/ReleaseRam/UsedRam/AvailableRam`) removed;
  master tracks used RAM only as in-memory script-process reservations.
- **Activity events & detail:** legacy `ActivityStarted/Ended`, `JobPromoted`, `CrimeAttempted`
  events and per-skill `ActivityProgress` have no master equivalent (scalar earned totals only).
- **Cloud upgrade:** any-higher-tier (legacy) → next-tier-only (master).
- Behaviour changes to be aware of: NUKE now requires owning a purchasable **NUKE program**
  (legacy NUKE needed only hacking level + open ports); port-program IDs renamed
  (`brutessh` vs legacy `brute-ssh`, …); network topology rewired (all 12 legacy hostnames kept,
  38 added, but only 3 of 15 legacy edges survive); shipped content includes test fixtures
  (`test-lab` faction, `test-augmentation`).

## 4. Terminal parity

Master registry (`NullByte.Core/Terminal/CommandRegistryFactory.cs`, 36 commands) covers:
`help/exit/clear/status`, `scan/analyze/connect/home`, `hack/grow/weaken/backdoor`,
`brutessh/ftpcrack/relaysmtp/httpworm/sqlinject`, `nuke`, `cancel`, 10 file commands, `edit`,
`run/mem/free/ps/kill/killall`.

Legacy ConsoleUI groups with **no terminal equivalent** on master (the gameplay exists via WPF
pages and/or `nb.*` ScriptApi, but not as terminal commands):

| Legacy group | Missing terminal commands |
|---|---|
| ActivityCommands | `study`, `train`, `work`, `crime`, `stop`, `focus`, `activity`, `skills` |
| AugmentationCommands | `augmentations`, `augmentations buy`, `install` |
| BotnetCommands | `botnet`, `botnet buy`, `botnet upgrade` |
| CloudCommands | `cloud`, `cloud buy`, `cloud upgrade`, `cloud rename` |
| DarkWebCommands | `darkweb`, `darkweb buy`, `programs` |
| DebugCommands | `debug` (`time`/`cheat`/`editor`) |
| DialogueCommands | `system` |
| FactionCommands | `factions`, `faction info/join/work/donate` |
| PersistenceCommands | `save`, `load`, `saves`, `reset` |
| PlayerCommands | `money` (partial: `status` shows funds) |
| SystemCommands | `journal`, `vscode` |
| ActionCommands | generic `openport <port\|all>` |
| NetworkCommands | `network` (text map; WPF graphical map exists instead) |

Also missing from the terminal experience: **hotkey bindings** (`Terminal/Hotkey.cs`,
`HotkeyBinding`), the **fullscreen framework** (panning views for network map/dialogue), the
**live-detail panel** during long commands, and legacy's raw cursor line editing (replaced by a
WPF TextBox with history/completion). New on master: `cancel` (Ctrl+C operation cancellation).

## 5. Persistence differences

- **Save-format incompatibility:** legacy saves are flat JSON v13 with 12 ordered migrations;
  master uses its own v9 envelope. There is **no legacy importer**; unknown content identity is
  rejected (`legacy.unknown`), and exact content-version match is required unless an
  `IGameSaveMigration` is registered (interface exists, zero production implementations).
- **Running script processes** were the one durable-state concept legacy saved that master
  dropped (see §2); they are persisted again as launch records (DECISIONS ##48). In-flight *timed operations* are not persisted on either branch (parity).
- **Narrative save section** absent (see §1).
- Everything else is at parity or expanded (per-skill XP, working directory, botnet, employment,
  programs/ports, cloud flag, clock split into simulation/accumulated/tick/speed, and persisted
  RNG state — the last being master-new; legacy's `System.Random` state was not saved).

## 6. Tooling & external integrations (M10 territory)

- **`NullByte.Tools`** balance CLI (`balance report|simulate|hacking|crimes|work`, progression/
  hacking simulators, crime/work comparators, execution-capacity and RAM-profile analyzers) and
  its tests — **missing**.
- **`NullByte.ContentEditor`** (WPF network/progression/narrative editors + save-game editor with
  money/skills/program/capability toggles, `ContentProjectSerializer` round-trip) — **missing**;
  master content is hand-edited JSON validated by `NullByte.Content` + Infrastructure providers.
- **`NullByte.Editor`** external-editor server and **`NullByte.vscode`** extension — **missing**
  (see §2). `NullByte.Shell` host glue was re-homed into Core/Infrastructure/Presentation.
- **CLI/settings:** legacy `--freeplay`, `--vscode[-port/-file]`, `--save-directory`,
  `--write-default-settings` options and editor settings are gone; master settings are
  theme/startup-animation/autosave/game-speed in `%AppData%/NullByte/settings.json` via the
  Settings page. (Docs still mention the VS Code extension/port — stale.)
- Legacy-only projects absent from master solution (7 src + 7 test on master vs 9 + 8 legacy):
  `NullByte.ConsoleUI(.Tests)`, `NullByte.ContentEditor(.Tests)`, `NullByte.Editor(.Tests)`,
  `NullByte.Shell(.Tests)`, `NullByte.Tools(.Tests)`, stub `NullByte`, `NullByte.vscode`.
  Several of those folders still exist on disk as untracked leftovers; they are not built.

## 7. Content comparison (counts)

| Content | Legacy (`Version0_8`) | Master | Verdict |
|---|---|---|---|
| Network servers / connections | 12 / 15 | 50 / 68 | Expanded; topology rewired (3/15 edges survive) |
| Port-bearing servers | 9 | 42 | Expanded |
| Capabilities | 32 | 7 (different IDs) | Partial — no runtime evaluation |
| Milestones / systems / relationships | 16 / 13 / 64 | 0 / 0 / — | Missing |
| Programs | 1 (`network-map`) | 7 (+ port openers, NUKE) | Expanded (temporary model) |
| Narrative events / discoveries | 16 / 3 | — | Missing |
| Activities (facilities/courses/companies/crimes) | 4 / 8 / 3 / 6 | identical (+ `allowedFacilityIds`) | Implemented verbatim |
| Factions | 7 | 7 + `test-lab` | Implemented (+ test content) |
| Augmentations | 24 | 24 + `test-augmentation` | Implemented (+ test content) |
| Balance values | 76 compiled-in `double`s | 76 JSON keys; legacy `gameSpeedMultiplier`, `analyzeDuration`, `donation*` dropped; `botnetMax*`, `cloudServerMaxCount` added | Partial (authored) |

## Suggested order to close the gaps

1. **M8 — progression/facts/narrative runtime** (milestone/capability evaluation over typed
   facts, narrative events/discoveries content, dialogue, journal, capability gating of
   commands/scripts, narrative persistence). This unblocks most other items' *gating* semantics.
2. **Scripting completion:** ~~persist/restore running processes~~ (done, DECISIONS ##48),
   language service + editor Run/diagnostics/RAM display, external-editor protocol if wanted.
3. **Gameplay deltas:** faction donations, periodic invitation evaluation, `openport all`,
   analyze-duration/balance restoration, activity events.
4. **Terminal parity** for the GUI-first systems, if terminal play is a goal.
5. **Tooling (M10):** content editor, balance tools, VS Code integration, save migration/import
   path from legacy v13 if compatibility is ever required.
