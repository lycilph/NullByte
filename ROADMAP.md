# NullByte Roadmap

This roadmap tracks the new WPF runtime architecture. The previous console game's milestones belong to `Version0_8` and are not the current sequence.

`IMPLEMENTATION_PLAN.md` is authoritative for architecture, detailed scope and acceptance criteria. The M1–M10 sequence below starts the new game-runtime work; earlier WPF shell/domain/content milestones are completed foundations, not part of this new numbering.

## Existing foundations

<details>
<summary>Completed before the runtime restart</summary>

- WPF application shell, navigation, themes, startup experience and terminal presentation.
- Core-owned terminal session and presentation-neutral terminal dispatcher.
- Domain foundation: GameState, Player, Network, Server and stable ServerId.
- Content and ScriptApi project boundaries with architecture tests.
- Authored network/progression definitions and validation.
- Infrastructure save serialization/storage and authored-content loading/adaptation.
- Existing build, formatting, test and wiki synchronization workflows.

</details>

**Current implementation status:** M1–M7 and M9 are implemented; M8 is in progress on `feature/m8-facts-content`. M8.1 foundations and M8.3 authored events, discoveries and durable narrative delivery are implemented; M8.2 progression and terminal capability enforcement are implemented for the current command surface, with WPF/ScriptApi enforcement still pending. M8.4 dialogue, M8.5 journal/WPF integration and M8.6 remaining persistence, prestige and hardening work are outstanding. See `M8_SPECIFICATION.md` for the detailed implementation status. Command/simulation/consequence rollback is not provided and remains a documented limitation.

## M1 — Game runtime contract and command pipeline
**Status: Complete**

The runtime contract, shared bounded command/query pipeline, actor-policy enforcement, focused immutable `GameDynamicView` and event-delivery lifecycle are implemented and tested. `Current` contains frequently changing values; stable world data is read through typed query/handler pairs on the owner thread. Transactional rollback for partially mutating failed handlers remains a known limitation.

**Outcome:** one authoritative, testable API for all state-changing requests and read-only state observation.

## M2 — Tick processing, game clock and simulation
**Status: Complete on `feature/m2-game-clock-simulation`**

The monotonic clock, configurable 50 ms fixed step, bounded catch-up scheduling, typed command/simulation fact buffering, owner-thread consequence processing and ordered tick publication are implemented. The full four-phase ordering, pause/speed semantics, command fairness, failed-step behavior, paused command facts and event/snapshot consistency are covered by tests. At the M2 milestone, no gameplay fact vocabulary or concrete progression/narrative processor was registered. The initial hack-completion fact was introduced with M3; progression and narrative processing remain planned for M8.

**Outcome:** predictable simulation progress without starvation or partial snapshots.

## M3 — Timed operations and first gameplay vertical slice
**Status: Complete on `feature/m3-timed-operations-gameplay`**

The fixed-step timed-operation lifecycle, pending command completion, actor ownership and owner-scoped cancellation are implemented. The first hack mechanics and terminal/WPF path are wired against an authored `home`/`foodnstuff` network. Completed hack attempts publish a typed Domain fact and an ordered Core event with the resulting snapshot; cancellation publishes neither. Tests cover successful and unsuccessful outcomes, pause/speed behavior, cancellation, ownership and post-completion cancellation. In-flight operation persistence is excluded from M5 and remains a separate future feature. Manual Ctrl+C uses the same operation lifecycle; script-lifetime cancellation is validated in M4.

**Outcome:** a playable action whose result, events and published state have consistent completion semantics.

## M4 — Minimal scripting framework and architecture validation
**Status: Complete on `feature/m4-roslyn-scripting`**

Introduce the initial C# scripting vertical slice using Roslyn. The new `NullByte.Scripting` project compiles top-level C# source into a collectible in-memory assembly and exposes only the parameterless `HackAsync()` and `Print(message)` through ScriptApi. Script calls use `Actor.Script(id)` and the shared Core command pipeline. The WPF workspace provides Run showcase script and Stop script actions, and script output is forwarded into the existing terminal transcript. Stopping a script cancels its actor-owned operations through Core, and the host waits for that cancellation command to be processed before returning. This is an architectural proof, not the full scripting runtime; execution budgets, semantic safety analysis, RAM accounting and a broader API remain later work.

**Outcome:** a working terminal-and-script vertical slice that proves both consumers share the same gameplay implementation.

## M5 — Persistence and restoration
**Status: Complete on `feature/m5-persistence-reconciled`**

The Core save coordinator captures the currently modelled durable world state and complete processed clock progress, stores versioned snapshots through Infrastructure, and restores a separate runtime before replacing the active session. Named manual slots, one protected autosave slot, independently configurable five-minute periodic autosaving and automatic startup restoration/final shutdown saving (both enabled by default), Settings-page save management, overwrite confirmation, and single-generation backups are implemented. Startup restores before displaying the main window. If restoration fails, the error is reported and the existing autosave is preserved by disabling automatic writes for that run. Restore validates format and exact content identity before replacement; legacy saves with unknown identity are rejected. Coordinator tests cover failure-safe replacement and successful disposal/replacement, while snapshot tests cover publication-boundary consistency. Active timed operations are deliberately excluded; their persistence remains a separate future design item. Running scripts are saved as launch records and started anew on load (DECISIONS ## 48).

**Outcome:** validated, atomic save/restore of the currently modelled runtime state, with named saves, backup protection and periodic recovery.

## M6 — Terminal command infrastructure
**Status: Complete**

The six existing terminal commands now run as registered command objects in Core. The registry supports aliases, multi-word command paths and argument metadata; dispatch, help and completion use the same registration model. The application-lifecycle-aware `exit` command is also registered with `quit` and `bye` aliases and requests a normal WPF window close. Execution and completion share the shell-style parser, and command-specific completion uses asynchronous typed queries for discovered hostnames and current-directory entries.

WPF delegates completion to Core and owns the interactive behavior: caret-aware replacement, Tab/Shift+Tab navigation and suggestion presentation. Opening or cycling a multi-match list only changes the highlighted suggestion; it does not modify the command input. Enter or double-click applies the highlighted suggestion, while Escape dismisses the list and leaves the input unchanged. A single unambiguous suggestion is applied automatically. Accepted completions add a trailing separator when needed, keyboard navigation keeps the selection visible, and session-only Up/Down command history restores the unfinished draft. Terminal gameplay actions continue through `IGame`; no Domain state is exposed to Presentation.

Capability/program visibility rules, hotkeys, specialized file/directory completion, command chaining, pipes and general-purpose shell scripting remain deferred.

**Outcome:** existing terminal behavior is preserved on an extensible, metadata-driven command framework with consistent parsing, explicit completion selection and session-only command history.

## M7 — Gameplay feature port
**Status: Complete**

Port legacy gameplay into the new Domain/Core runtime in independently testable slices.

### M7.1 — Player network state and navigation
**Status: Complete**

Player discovery, current location and the authored home server are durable. The terminal provides `scan`, timed `analyze`, `connect` and `home`; typed network queries expose only discovered servers and discovered-to-discovered connections; dynamic snapshots contain frequently changing player state and botnet lifetime earnings only. The old `network` listing command is removed; the graphical map is deferred to a later Program.

### M7.2 — Server actions
**Status: Complete**

The Domain now owns the shared balance configuration, skill-level formulas, server-operation formulas and server-action mechanics for Hack, Grow, Weaken and Backdoor. Player skill experience is tracked independently for Hacking, Strength, Defense, Dexterity, Agility and Charisma, with levels derived from the shared skill formulas. Server state includes the action-related properties and invariants, including required hacking level, base difficulty, growth parameter, root access and backdoor state.

The timed terminal Hack, Grow, Weaken and Backdoor commands use these formulas and mechanics, including legacy success/failure experience behavior. Manual operations use one thread; thread counts remain available to scripting-facing mechanics. The Analyze command uses a fixed two-second duration.

**Outcome:** legacy server-action rules are brought into the new Domain/Core runtime without reintroducing the old console architecture.

### M7.3 — Programs and network map
**Status: Complete**

Authored progression content in Content/progression.json defines the temporary M7 programs and mock capabilities; Infrastructure validates and maps those definitions into Core's immutable catalog projection. The catalog defines Network Map Software ($500), BruteSSH ($1,000), FTPCrack ($10,000), relaySMTP ($50,000), HTTPWorm ($250,000), SQLInject ($1,500,000) and NUKE ($100). Programs are purchased through a dedicated Dark Web workspace page. The five port openers (`brutessh`, `ftpcrack`, `relaysmtp`, `httpworm` and `sqlinject`) and `nuke` take no hostname argument and always operate on the player's current server. NUKE grants root access only when the program is owned, the hacking-level requirement is met and the server's required number of ports are open. A separate Network Map workspace page is gated by Network Map Software and displays only discovered servers and links between discovered servers, with current location, root and backdoor state. Save format v8 persists program ownership, server port configuration and opened ports; v7 and older saves migrate with no purchased programs and no opened ports.

The program IDs and direct ownership checks are a deliberately temporary M7 boundary, not the M8 progression/capability implementation.

**Outcome:** legacy program purchasing, port-opening and nuke gameplay are available through the new Domain/Core/WPF architecture, with a purchase-gated discovered-network map.

### M7.4 — Virtual file system and file commands
**Status: Complete**

The Domain owns a host-independent, per-server virtual file system keyed by `ServerId`, with legacy path limits, file timestamps, change notifications and empty-directory retention. The player working directory is resolved against the connected server and resets to root on server changes or removal of its current directory. Core registers `ls`, `cd`, `pwd`, `cat`, `mkdir`, `rmdir`, `rm`, `mv` and `scp` through typed game commands. Save format v5 persists files, directories and working-directory state; v4 saves migrate with an empty file system and root directory. This milestone covers terminal file-management commands only; editor integration is tracked separately in M7.5. Script commands/runtime, capability checks, progression and narrative integration remain out of scope.

**Outcome:** legacy file-management behavior is available through the WPF-era Domain/Core architecture.

### M7.5 — AvalonEdit workspace and virtual file integration
**Status: Complete**

The WPF workspace integrates AvalonEdit as a general-purpose text editor with theme-aware C# syntax highlighting, document lifecycle, undo/redo and search/replace. The game publishes location and working-directory change events consumed directly by the terminal session, and `edit <filename>` returns an editor-open request in its terminal result so Presentation opens a virtual file through the existing unsaved-change confirmation flow. Typed Core editor-file commands read and write the existing Domain virtual file system on the game owner thread. The editor supports opening existing files, saving edits and creating files, reports missing-file and write errors, and guards unsaved changes when opening another file or creating a new document. Opened files retain their game-session and server identity so a session or server switch cannot silently redirect a save. Reads completing after session replacement are discarded. The editor also retains the file modification timestamp; Core rejects saves if the file was changed or deleted externally since it was opened, preventing terminal/editor lost updates. Changing the path is an explicit save-as to the active server.

**Outcome:** the in-game editor operates on the same per-server virtual files as terminal commands without introducing a second storage mechanism or allowing Presentation to access Domain directly.

**Superseded presentation (builtin editor, Phases 1–2 implemented):** the single-document workspace page above was replaced by the full-window, shell-level builtin editor specified in `EDITOR_SPECIFICATION.md` — Explorer tree, multi-tab documents (scripts and plain files such as `.txt`), breadcrumbs/File Info/status bar, inline save-as, a guarded application close, server/script RAM display, save-then-run via the script launcher, and a per-document Problems/Output bottom panel. The Core/VFS behaviour and guards described above are unchanged and now apply per document.

### M7.7 — Cloud Servers
**Status: Complete**

Cloud servers are ordinary servers flagged `IsCloudServer`, purchased through an always-available workspace page: $100,000 base cost doubling per owned server (maximum five), RAM tiers of 8–256 GB where buying above 8 GB also pays the summed intermediate tier upgrades ($50,000 base, doubling per tier). A purchased server has no money, minimum security, root access, starts discovered and connected to the home server, and keeps its identity and home connection when upgraded or renamed. Domain owns the pricing formulas and authored balance values; Core handles purchase, next-tier upgrade and rename commands and the `GetCloudServersQuery` state read on the owner thread. Save format v9 persists the cloud flag; older saves migrate as non-cloud, and prestige installation loses cloud servers with the rest of the network. Legacy terminal commands, scripting API, network-map marker and first-botnet-node capability unlock are not ported in this slice.

**Outcome:** legacy cloud-server ownership is available through the new Domain/Core/WPF architecture, closing the M7 gameplay port.

### M7.8 — Work, Study, Training and Crime
**Status: Implemented**

Domain owns shared activity lifecycle/progress, course/facility/company/career/rank/crime definitions, and durable employment/reputation. Infrastructure maps the legacy-authored activity catalogue into Core DTOs; Core maps them to Domain concepts. Study, training, work and crime advance in the existing fixed-step simulation. Focused activities receive full rewards; background activities receive 80%, with course costs unchanged. Crime chance is evaluated for each resolved attempt using current skills and the persisted random sequence; failed attempts award partial experience and no money. Repeated attempts are the default, with a single-attempt option.

Typed Core commands start, stop and change activity mode; queries expose configuration and activity state. `GameDynamicView` publishes the active or most recently stopped/completed activity so all four activity pages can show its status. Save format v7 persists active progress and company employment/reputation. Restored activity progress resumes in background mode. The four workspace entries use one shared status/progress view. Faction work is excluded.

### M7.9 — Factions and Faction Work
**Status: Planned; separate design required**

Investigate the legacy faction system, including invitations, membership, entry requirements, faction reputation and favor, work types and related progression. Define its Domain, Core, content and persistence boundaries before implementation. M7.8 has no faction state or faction-work dependencies.

## M8 — Progression, facts and narrative runtime
**Status: In progress on `feature/m8-facts-content` (M8.3 play-tested and accepted)**

M8.1 facts/content foundations and M8.3 authored events, discoveries and delivery are implemented. M8.2 implements Tutorial/Freeplay capability derivation and the audited legacy unlock sequence for registered terminal commands; WPF and ScriptApi enforcement remain to be completed. M8.4 dialogue, M8.5 journal/WPF integration and M8.6 remaining persistence/prestige hardening are pending. The first resolved hack in a new progression run is guaranteed to succeed; the guarantee is consumed only on resolution and is persisted.

**Outcome:** authored progression and narrative respond deterministically to gameplay.

## M9 — Scripting and extended gameplay
**Status: Implemented on `integration/m9-scripting` (Slices 1–4; CI green, PR preparation)**

Extend the ScriptApi with broader gameplay/query capabilities and add script policy enforcement, RAM accounting and further gameplay systems. Script shutdown cancels all operations owned by that script; individual operation cancellation remains catchable without terminating the script. M8 is being implemented in parallel; ScriptApi capability enforcement remains pending while the terminal command surface already uses the new capability system.

Slice 1 (implemented): server actions accept an optional explicit hostname (discovered servers only) and a thread count; the terminal keeps its current-server behaviour. `SleepCommand` provides game-time waiting as a timed operation. The ScriptApi gains Grow/Weaken/Backdoor/Nuke/OpenPort, server inspectors, `ScanAsync`, `SleepAsync` and `Print(object?)`, routed through the same Core commands/queries as `Actor.Script(id)`. The compiler now runs a semantic security analyzer (banned namespaces/types/members, blocking calls, non-cooperative loops) and a RAM analyzer (1.6 GB base plus `[RamCost]` per distinct API method); diagnostics are structured.

Slice 2 (implemented): scripts launch as processes from virtual files on a host server (`ScriptService`): root access and RAM (static cost × threads, reserved in-memory in the scripting host) are checked at launch, the process runs in the background with args, an empty script hostname now defaults to the host server, and stopping/killing a process cancels its operations through Core. `#include "path"` libraries are supported (cycle/depth/missing diagnostics, declarations only). The terminal gains `run`, `mem`, `free`, `ps`, `kill` and `killall` through the Core-owned `IScriptLauncher` port, and scripts gain `nb.RunAsync/ExecAsync/PsAsync/Kill/KillAll/ScriptRunningAsync/GetScriptRamAsync` with real used-RAM reporting. Session replacement cancels processes; saves keep a launch record per running process and start those scripts anew on load (DECISIONS ## 48). Slice 3 (implemented): sub-APIs `nb.Player` (money/skills), `nb.Files` (list/read/write/delete/move/copy against an explicit server via the new targeted `ServerFileCommand`), `nb.Botnet`, `nb.Cloud` (purchase/next-tier upgrade/rename by hostname), `nb.Activities` (background work/study/train, one-shot `CrimeAsync` that polls the activity state to resolution, status/job/reputation lookups by catalogue id or display name), and read-only `nb.Factions`/`nb.Augmentations`. Joining/working for factions and buying/installing augmentations stay terminal/UI actions, as in legacy.

Slice 4 (implemented): production games use `ScriptRestrictedActorPolicy`, denying script actors the debug-money, purchase/join/faction-work and connected-server file commands through the central policy (`script-command-forbidden`). Known remaining limitations, unchanged from legacy: CPU-bound scripts are cooperatively cancelled only (no forced interruption, no execution-time budget), assembly separation is an API boundary rather than a sandbox, processes/RAM reservations are in-memory only (not saved), and terminal capability gating is implemented in M8.2; ScriptApi capability enforcement remains pending.

**Outcome:** scripts use the same authoritative command and query boundaries as other actors.

## M10 — Content tooling and external integrations
**Status: Planned**

Rebuild content authoring against the Content project and design new external integration contracts.

**Outcome:** content and integrations evolve independently of the running game.

---

## Historical roadmap

The previous implementation's milestones belong to `Version0_8`. Consult that branch when researching the old console implementation.



