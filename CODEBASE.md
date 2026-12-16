# NullByte Codebase Map

## Purpose

This document maps the repository as it exists on the current WPF development line. It is a navigation aid, not a claim that planned runtime components already exist. For target design see `ARCHITECTURE.md`; for milestone scope and acceptance criteria see `ROADMAP.md`.

## Current repository structure

The current source tree is intentionally smaller than the earlier runtime documentation described:

```text
/
├── .github/workflows/          CI and wiki publication workflows
├── NullByte.slnx               solution
├── NullByte.Presentation/      WPF application and presentation
│   ├── App.xaml(.cs)            resources and composition root
│   ├── Views/                   feature-organized WPF views, including Dark Web and Network Map
│   ├── ViewModels/              MVVM presentation projections, including program purchase and network map pages
│   ├── Services/                application settings, theme and presentation services
│   └── Resources/               themes, styles and templates
├── NullByte.Core/              application contracts and use cases
│   ├── Terminal/                terminal session, dispatcher and command framework
│   ├── Lifecycle/               application-lifetime abstraction
│   ├── Persistence/             save contracts, models, capture, restoration and coordination
│   │   ├── Contracts/            save-store and coordinator ports
│   │   ├── Model/                durable save snapshot and slot metadata
│   │   ├── Capture/              runtime snapshot capture contract and projection factory
│   │   ├── Restoration/          reconstruction of a fresh runtime state
│   │   └── Coordination/         save/load workflow orchestration
│   ├── Integrations/            external-editor application operations and host lifecycle contracts
│   ├── GameRuntime/             game owner and focused runtime subsystems
│   │   ├── Commands/             command contracts, actors and policy
│   │   ├── Sessions/             active runtime ownership and replacement
│   │   ├── Operations/           live timed-operation lifecycle
│   │   ├── Time/                 game clock and restore checkpoint
│   │   ├── Simulation/           tick context and fact processing
│   │   ├── Views/                immutable consumer projections and streams
│   │   ├── Events/               ordered game event stream
│   │   └── Streaming/            shared asynchronous broadcast primitive
│   └── Gameplay/                game factory, initial-world contracts, typed commands and randomness
├── NullByte.Domain/            runtime domain model
│   ├── GameState.cs             session aggregate root and virtual file-system owner
│   ├── Activities/              activity definitions, lifecycle, progress and employment state
│   ├── Players/                 Player money, home/current server and discovery state
│   ├── Networking/              Network, Server, ServerId and supported/opened server ports
│   ├── Progression/             Tutorial/Freeplay progression and resolved-hack state
│   ├── Gameplay/                server-action rules and outcomes
│   ├── Facts/                   typed facts for network, access, files, scripts, purchases and activities
│   └── Simulation/              synchronous simulation boundary returning step facts
├── NullByte.Content/           authored network/activity/progression/narrative definitions and validation
├── NullByte.ScriptApi/          script-facing contract boundary
├── NullByte.Scripting/          Roslyn compiler, collectible loader and script host
├── NullByte.Infrastructure/    external adapters and persistence mechanics
│   ├── Content/                 authored network/activity/progression catalog adapters
│   ├── Integrations/            loopback WebSocket transport, protocol dispatch and discovery
│   └── Persistence/             Serialization/, Migration/ and Storage/
├── NullByte.Core.Tests/        Core runtime, clock, simulation-loop and event-delivery tests
├── NullByte.Domain.Tests/      domain behavior tests
├── NullByte.Content.Tests/     authored-content validation tests
├── NullByte.Infrastructure.Tests/ infrastructure tests
├── NullByte.Presentation.Tests/ WPF presentation/integration tests
├── NullByte.Scripting.Tests/    Roslyn compilation and script runtime tests
├── Architecture.Tests/         dependency architecture tests
├── NullByte.vscode/             separately maintained VS Code extension
├── Scripts/                     repository scripts
├── wiki/                        generated/published wiki source copy
└── *.md                         architecture and project documentation
```

The solution's `src/` and `Test/` folders, where present, are virtual solution folders rather than physical directories.

## Project responsibilities

| Project | Current contents/responsibility |
|---|---|
| `NullByte.Presentation` | WPF executable, presentation, navigation, application settings/services and composition root |
| `NullByte.Core` | Active game-session ownership, terminal session/dispatcher, save coordinator/snapshot/store contracts, command pipeline, fixed-step clock, timed-operation lifecycle, game factory and gameplay commands |
| `NullByte.Domain` | GameState, Player, Network, Server, ServerId, typed `IGameFact` contract and simulation coordinator |
| `NullByte.Content` | Authored network, activity and progression definitions, conditions and validation |
| `NullByte.ScriptApi` | Script-facing `IScriptApi` root, focused server/network/process sub-API contracts and immutable result DTOs |
| `NullByte.Scripting` | Roslyn compilation, generated entry point, collectible assembly loading, execution lifecycle and Core adapter |
| `NullByte.Infrastructure` | Versioned save serializer/storage (format v12) and validated authored content providers |
| `NullByte.Core.Tests` | GameRuntime contracts, concurrency, FIFO, owner-thread, cancellation, clock and simulation-loop tests |
| `NullByte.Domain.Tests` | Domain invariants and state-transition tests |
| `NullByte.Content.Tests` | Content validation tests |
| `NullByte.Infrastructure.Tests` | Persistence, content-loading and architecture-boundary tests |
| `NullByte.Presentation.Tests` | WPF view-model and presentation integration tests |
| `NullByte.Scripting.Tests` | C# compilation, API execution, awaited gameplay and output tests |
| `Architecture.Tests` | Automated project dependency rules |

The WPF project targets Windows. Core and Domain are plain .NET projects and must remain independent of WPF.

## Domain

Important current files:

- `NullByte.Domain/GameState.cs` — aggregate root for Player, Network, VirtualFileSystem, activities and employment.
- `NullByte.Domain/Activities/ActivityDefinitions.cs` — activity/catalog definitions, lifecycle and durable company employment/reputation.
- `NullByte.Domain/Files/` — virtual file and directory storage, path validation/resolution and working-directory rules.
- `NullByte.Domain/Players/Player.cs` — includes the current directory and resets it when the connected server changes.
- `NullByte.Domain/Players/Player.cs` — player state, decimal money operations and six-skill experience collection.
- `NullByte.Domain/Players/PlayerSkills.cs` and `SkillKind.cs` — per-skill accumulated experience and the six supported skill kinds.
- `NullByte.Domain/Gameplay/BalanceConfig.cs`, `SkillFormulas.cs`, `ServerOperationFormulas.cs` and `ServerActionMechanics.cs` — shared balance values, derived skill levels, server-action calculations and state transitions for Hack/Grow/Weaken/Backdoor.
- `NullByte.Domain/Gameplay/ActivityFormulas.cs` — focused/background reward factors and work/crime reward calculations.
- `NullByte.Domain/Gameplay/ServerActionOutcomes.cs` — immutable outcomes returned by server-action mechanics.
- `NullByte.Domain/Networking/Network.cs` — server ownership, ID/hostname lookup and undirected connections.
- `NullByte.Domain/Networking/Server.cs` — server runtime properties and invariants.
- `NullByte.Domain/Networking/ServerId.cs` — stable server identity.
- `NullByte.Domain/Facts/IGameFact.cs` and `GameFactIds.cs` — typed fact contract and stable, code-owned fact vocabulary.
- `NullByte.Domain/Facts/*Fact.cs` — immutable facts for hacking, network, server access, files, scripts, botnet/cloud purchases and activities; command/simulation boundaries emit them for resolved outcomes.
- `NullByte.Domain/Simulation/IGameSimulation.cs` and `GameSimulation.cs` — synchronous simulation boundary/coordinator returning facts produced by each step.

Tests are in `NullByte.Domain.Tests/`: GameState, Player, Network, Server and Simulation test classes. Reusable domain test setup is under `NullByte.Domain.Tests/Infrastructure/`.

## Core

Current Core code is organized around the terminal, game-runtime and persistence boundaries:

### Terminal

- `Terminal/ITerminalSession.cs` and `TerminalSession.cs` — terminal prompt/transcript ownership and submission coordination. The session listens directly to game location and working-directory events to update the prompt.
- `Terminal/IRoutineDispatcher.cs` and `Terminal/RoutineDispatcher.cs` — terminal dispatch contract and game-aware routine dispatcher. Gameplay commands use typed game requests; `exit` delegates application shutdown through `IApplicationLifetime`.
- `Terminal/TerminalResult.cs` — terminal-specific dispatch result.
- `Terminal/RoutineDescriptor.cs`, `RoutineArgumentDescriptor.cs`, `IRoutine.cs`, `RoutineContext.cs`, `RoutineRegistry.cs` and `RoutineRegistryFactory.cs` — command metadata, execution contract, application context, aliases, multi-word command paths, argument metadata and built-in registration, including `exit` (`quit`/`bye`).
- `Terminal/Commands/FileSystemTerminalCommand.cs` — thin adapters and current-server path completion for the ten file commands (the nine M7.4 commands plus `copy`/`cp`).
- `Terminal/Commands/EditTerminalCommand.cs` — returns an editor-open request in `TerminalResult`, with current-directory path completion.
- `Terminal/CommandLineParser.cs`, `CommandLineParseResult.cs` and `CommandLineCompletionParseResult.cs` — shared shell-style tokenization for strict execution parsing and tolerant caret-prefix completion parsing, including replacement ranges.
- `Terminal/CompletionService.cs`, `CompletionContext.cs`, `CompletionResult.cs`, `CommandSuggestion.cs` and `IRoutineCompleter.cs` — command/alias/path and command-specific completion contracts/service.
- `Terminal/ServerHostnameCompleter.cs` — hostname suggestions loaded asynchronously through `GetNetworkOverviewQuery`, limited to discovered servers.
- `Terminal/Commands/Help.cs`, `Exit.cs`, `Clear.cs`, `Status.cs`, `Hack.cs`, `Grow.cs`, `Weaken.cs` and `Backdoor.cs` — built-in terminal commands.
- `Terminal/Commands/Scan.cs`, `Analyze.cs`, `Connect.cs` and `Home.cs` — `scan`, `analyze`, `connect` and `home` terminal commands. `connect` completion is limited to discovered adjacent servers.
- `Terminal/TerminalOutputEntry.cs` — presentation-neutral output text and semantic kind.

### Game runtime

- `GameRuntime/IGame.cs` and `GameRuntime/GameRuntimeOptions.cs` — public runtime contract and owner-loop configuration.
- `GameRuntime/Game.cs` — dedicated owner thread, shared bounded FIFO command/query/save-capture mailbox, fixed-step simulation scheduling, dynamic snapshot publication and lifecycle. Durable save snapshots are projected only on explicit request at a publication boundary by `Persistence/Capture/GameSaveSnapshotFactory.cs`.
- `GameRuntime/GameLoopHealthMonitor.cs` — owner-thread-only monitor that writes one log message per reporting interval (trace when idle or healthy, warning when behind or overloaded) (steps simulated vs due, step time, busy share, step-cap saturation, discarded game time, mailbox peak) with an Idle/Healthy/Behind/Overloaded status. Enabled by `GameRuntimeOptions.Logger`.
- `GameRuntime/Commands/` — typed command pipeline, actor identity, command results and actor-policy contracts, including `ScriptRestrictedActorPolicy`, `IntegrationRestrictedActorPolicy` and `CapabilityActorPolicy` (production script/integration restrictions plus authored capability enforcement, composed by `GameFactory`).
- `GameRuntime/Sessions/` — active runtime ownership, replacement notification and previous-session disposal.
- `GameRuntime/Operations/` — live timed-operation registration and completion context. These operations are runtime-only and are deliberately excluded from saves.
- `GameRuntime/Time/` — monotonic scaled game clock, lifecycle state, accumulator and restore checkpoint.
- `GameRuntime/Simulation/` — tick context, staged facts/events and fact processing.
- `GameRuntime/Queries/GetJournalGuideQuery.cs` — immutable capability-filtered journal guide projection (including separately gated script execution, process inspection and process control entries), ordered by granting milestone with milestone name + path order on each entry. The WPF Briefing Path journal (`ViewModels/Workspace/JournalViewModel.cs`, `Views/Workspace/JournalView.xaml`) renders it in the workspace centre pane behind Terminal/Journal header tabs.
- `GameRuntime/Views/` — `GameDynamicView`, its focused factory and latest-snapshot stream. It contains frequently changing player, operation, botnet lifetime earnings, activity progress and run-local faction reputation values. Botnet node state, network and filesystem data are exposed through typed query DTOs.
- `GameRuntime/Events/` and `GameRuntime/Streaming/` — ordered event publication and shared asynchronous broadcast primitive. `FileChangedEvent` carries coalesced per-tick VFS changes (the runtime subscribes to the Domain VFS `Changed` notifications and drains them at publication).
- `Gameplay/IGameFactory.cs`, `Gameplay/Catalogs/IInitialNetworkProvider.cs`, `Gameplay/Catalogs/InitialNetworkDefinition.cs` and `GameFactory.cs` — initial-world composition using a Core-owned provider contract.
- `Gameplay/Catalogs/IActivityCatalogProvider.cs` and `Gameplay/Activities/ActivityCommands.cs` — required Core-owned activity-catalog port/DTOs and typed start/stop/mode commands for the four activity areas.
- `GameRuntime/Queries/GetActivityConfigurationQuery.cs`, `GetActivityStateQuery.cs` and `GetSkillProgressQuery.cs` — activity configuration, live-state and skill-progress query DTOs/handlers, including current crime success chance.
- Activity catalog DTOs are mapped in `GameFactory`; the simulation receives that catalog and the seeded random source.
- `Gameplay/ServerActions/HackCommand.cs`, `HackCommandHandler.cs`, `HackResult.cs`, `HackCompletedEvent.cs`, `GrowCommand.cs`, `GrowCommandHandler.cs`, `WeakenCommand.cs`, `WeakenCommandHandler.cs`, `BackdoorCommand.cs` and `BackdoorCommandHandler.cs` — timed server actions against the resolved target server (current server for terminal calls; an explicit discovered hostname for scripts), Domain mechanics integration and actor-owned cancellation. `ConnectCommandHandler` permits direct connections to discovered servers with an installed backdoor.
- `Gameplay/ServerActions/NukeCommand.cs`, `NukeCommandHandler.cs`, `OpenServerPortCommand.cs` and `OpenServerPortCommandHandler.cs` — NUKE and the five port-opening commands; terminal calls pass no hostname and target the current server, scripts may name a discovered server. Port names cross Core as strings (`ssh`, …).
- `Gameplay/ServerActions/AnalyzeCommand.cs` and `AnalyzeCommandHandler.cs` — timed server analysis with a fixed two-second duration, including root-access, backdoor, port, money, security and RAM status.
- `Gameplay/Networking/ScanCommand.cs`, `ScanCommandHandler.cs`, `ConnectCommand.cs`, `ConnectCommandHandler.cs`, `HomeCommand.cs` and `HomeCommandHandler.cs` — player network discovery and navigation.
- `Gameplay/Randomness/IRandomSource.cs` and `SystemRandomSource.cs` — injectable randomness used by gameplay mechanics; random-source policy belongs to gameplay, not the runtime scheduler.
- `Files/FileOperationCommand.cs` and `FileOperationCommandHandler.cs` — typed owner-thread operations for listing, navigation, reading, creating, deleting, moving and copying virtual files/directories.
- `Files/EditorFileCommand.cs` and `EditorFileCommandHandler.cs` — typed owner-thread read/write operations used by the WPF editor; without a target server paths resolve against the active server and working directory, with `TargetServerId` they are root-relative on that discovered server.
- `GameRuntime/Views/GameFileView.cs` — immutable current-server file listing; the complete per-server projection is internal to save capture.

The `GameSession` owns the current `IGame`; long-lived consumers resolve the active runtime through `IGameSession` and rebind when it changes. Replacement is performed only after a new runtime has been reconstructed. The previous runtime is disposed after consumers are notified.

The Core terminal dispatcher resolves registered command objects after parsing input with the shared strict parser. The game publishes location and working-directory change events, which the terminal session consumes directly to maintain its prompt. The `edit <filename>` command returns the requested virtual path in `TerminalResult`; Workspace opens the file through the existing editor workflow and navigates only after a successful open. The built-in registry drives help and command completion; gameplay and file commands use the existing IGame request pipeline. `ls`, `cd`, `pwd`, `cat`, `mkdir`, `rmdir`, `rm`, `mv`, `copy` (alias `cp`; files only, copies into an existing directory destination keeping the source name, and does not overwrite) and `scp` are thin adapters over Core handlers and Domain virtual-file operations. Completion requests use the tolerant parser and asynchronous typed queries for the relevant network or directory projection. M7.4 has no narrative or scripting integration. M7.1 removes the former `network` listing command; the graphical network map will be introduced later as a Program. The built-in `exit` command delegates shutdown through `IApplicationLifetime` and is aliased as `quit` and `bye`.


### External integrations

- `Integrations/IExternalIntegrationApplication.cs` and `ExternalIntegrationApplication.cs` — transport-independent workspace, directory/file and scripting-language operations. File access is submitted through typed Core commands under `ActorKind.Integration`.
- `Integrations/IExternalIntegrationHost.cs`, `IntegrationHostStatus.cs` and `IntegrationHostState.cs` — independently controlled start/stop/restart contract and immutable lifecycle status.
- `Files/EditorDirectoryCommand.cs` and `EditorDirectoryCommandHandler.cs` — owner-thread directory listing for an explicitly targeted, discovered server. `EditorFileCommand` remains the read/write command used by both the builtin editor and integration boundary.
- `GameRuntime/Commands/IntegrationRestrictedActorPolicy.cs` — explicit allow-list for integration-originated editor file commands, layered with script and capability policies.

### Persistence

- `Persistence/Contracts/` — Core-owned save-store, slot-store and save-coordinator ports.
- `Persistence/Model/` — immutable durable save snapshot, content identity and slot metadata.
- `Persistence/Capture/` — `IGameSaveSnapshotSource` plus `GameSaveSnapshotFactory`; the runtime owns capture timing and publication consistency, while the factory maps authoritative `GameState` directly into the durable save model, independent of presentation views and query results.
- `Persistence/Restoration/` — validates and reconstructs a fresh `GameState` and `GameClockRestoreState`; live timed operations are not restored.
- `Persistence/Coordination/` — save/load orchestration, serialized slot operations and active-session replacement. Through the optional `Scripting/IScriptProcessPersistence` port it attaches one launch record per running script process (`GameSaveSnapshot.ScriptProcesses`) when saving and, after a load has replaced the session, asks the scripting host to start those scripts anew (non-blocking; the load never fails because of them).

Save format v5 stores per-server file contents, empty and non-empty directories, file timestamps and the player's working directory. The v4-to-v5 migration adds empty file/directory collections and a root working directory; older formats pass through this migration after their existing ordered upgrades.

The Core project contains the `GameRuntime` command pipeline, actor-policy contracts, bounded mailbox, dedicated owner thread, immutable snapshots, asynchronous event delivery and fixed-step clock/simulation loop. The clock uses a monotonic `TimeProvider`, defaults to 50 ms steps and retains backlog; catch-up is bounded to four steps per owner-loop iteration. Command, operation-completion and simulation facts are combined per tick and passed to the production composite facts processor (progression and narrative processors) before ordered events and the snapshot are published. The initial hack handler delegates tunable rules to Domain and uses an injectable random source. Completed hack attempts publish a typed Domain fact and ordered Core event; canceled attempts publish neither. Timed operations retain their initiating Actor, appear in immutable `GameDynamicView` snapshots and keep command tasks pending until completion publication. Typed queries share the same bounded FIFO mailbox and complete after the matching dynamic snapshot is published. Individual and actor-owned cancellation are serialized on the game thread. M5 persists durable world state and clock progress; M8 extends save snapshots with progression and narrative-delivery state, while active timed operations remain excluded. Script processes persist launch records rather than execution state.

## Infrastructure and content

Infrastructure owns external mechanics:
- `Integrations/WebSocketExternalIntegrationHost.cs` — loopback-only WebSocket listener, per-start bearer credential, discovery document, protocol negotiation, bounded connection handling and independent runtime lifecycle.
- `Integrations/ExternalIntegrationProtocolHandler.cs` — versioned protocol method dispatch into the Core integration application contract; the transport does not expose WPF or Domain types.
- `Persistence/` — current save DTOs (`GameSaveDtos.cs`), JSON serializer and format exceptions, the versioned save-format migration pipeline, and atomic file storage implementing the Core contracts; the reserved autosave slot is protected from deletion.
- `Content/ContentManifestProvider.cs` — reads and caches the manifest identity and resolves generic content-file entries, rejecting rooted paths and paths outside the content directory.
- `Content/NetworkContentProvider.cs`, `ActivityCatalogProvider.cs`, `BalanceConfigProvider.cs` and `NarrativeCatalogProvider.cs` — resolve filenames through the shared manifest provider, validate typed Content definitions and map them to Core-owned runtime catalogs without depending on Domain.

Content owns authored network, activity, progression, narrative-event and discovery definitions, typed condition definitions and validation. `Content/activities.json` is loaded by Infrastructure through typed Content definitions and validation, then mapped to Core DTOs; the game factory has no hard-coded activity-catalog fallback. These are not live Domain entities. ScriptApi exposes a focused root `IScriptApi` with `Player/Files/Botnet/Cloud/Activities/Factions/Augmentations`, `Storage`, `Print` and `SleepAsync`; operational methods are grouped as `nb.Server` (server actions, inspectors and root access), `nb.Network` (`ScanAsync`, `ConnectAsync`) and `nb.Process` (launch, inspect and control processes). Each sub-API contract carries the original `[RamCost]` metadata and immutable result DTOs. `NullByte.Scripting` compiles C# source with Roslyn (security analyzer NB1007–NB1009, RAM analyzer and `#include` NB1001–NB1006 run before emit; structured `ScriptDiagnostic` results), loads the emitted assembly in a collectible context and adapts API calls to the session game's `IGame` commands/queries using `Actor.Script(id)`; ScriptApi queries and direct process-launcher operations enforce capabilities against the live game projection, with missing grants denied. `Runtime/ScriptService` (the `IScriptLauncher` and `IScriptProcessPersistence` implementation) launches file-based processes on host servers with in-memory RAM reservations, remembers which process launched which, captures launch records — including each process's `nb.Storage` contents as a locked deep-copy snapshot (`Runtime/ScriptStorageDictionary`) — of the processes that no running script would launch again, and restarts saved records in the background after a load with their storage restored under the same storage ID, reporting each attempt through `ProcessRestartAttempted`. Compiled scripts reference ScriptApi plus a deliberately small allow-list of platform assemblies, but not Core or Domain; the Scripting host references Core and ScriptApi. Server actions accept an optional hostname (discovered servers only; empty means the script's host server) and thread counts; see DECISIONS ## 41–46. Core terminal `run/mem/free/ps/kill/killall` live in `Terminal/Commands/RunScript.cs` (plus `ScriptMemory.cs`, `ScriptFree.cs`, `ScriptPs.cs`, `ScriptKill.cs`, `ScriptKillAll.cs`) against the launcher port. Each script sub-API is implemented by a small adapter over the shared `ScriptApiAdapter` and existing Core queries/commands; targeted file access for scripts is `NullByte.Core/Files/ServerFileCommand.cs` (+ handler, registered in `GameFactory`).

## WPF presentation

Content includes the authored M7.8 activity catalogue (`Content/activities.json`) alongside network and progression content.

- `NullByte.Presentation/App.xaml` and `App.xaml.cs` — application resources and composition root; restores the autosave before showing the main window, preserves a failed autosave by disabling automatic writes for that run, and registers the active `IGameSession`, save coordinator, and five-minute autosave service.
- `Services/WpfApplicationLifetime.cs` — adapts Core's `IApplicationLifetime` port to a dispatcher-scheduled `MainWindow.Close()`. `App.OnMainWindowClosing` intercepts the first close, asynchronously disposes the service provider, then schedules the final close after disposal. The `exit` command therefore follows the same cleanup path as the window close button.
- `Services/IAutosaveControl.cs` and `Services/AutosaveService.cs` — expose live preference reconfiguration, startup restoration, periodic autosave, status reporting and the final shutdown save. Disabling periodic saves prevents future scheduled attempts without aborting an in-flight save. Final-save failures are retained and shown before orderly application close; a failed startup restore blocks automatic writes for the rest of that run.
- `Services/IUserDialogService.cs` and `WpfUserDialogService.cs` — presentation-facing asynchronous dialog contract; information, error and confirmation messages use the shared custom NullByte dialog, while new-game creation uses a mode-selection dialog. Both are hosted by MahApps `CustomDialog`; the shell registers its view-model context with MahApps `DialogParticipation`.
- `Services/IActiveActivityDialogService.cs` and `WpfActiveActivityDialogService.cs` — single-instance MahApps host for the live-bound focused-activity dialog; show/hide operations are serialized on a gate so a hide requested during the show animation still applies.
- `ViewModels/Settings/SettingsViewModel.cs` and `Views/Settings/SettingsView.xaml` — game-speed preference, external-editor integration start/stop/restart controls and status, save-slot management, load/delete confirmations, Tutorial/Freeplay new-game selection and autosave status. The selection uses the Core `NewGameMode` persistence contract; `GameSaveCoordinator` maps it to Domain progression state, captures a fresh game's snapshot and writes the replacement autosave before swapping the active session.
- `ViewModels/Shell/ShellViewModel.cs` — shell navigation and pause/resume controls that follow the active session.
- `Views/Dialogs/SystemMessageDialogView.xaml` — theme-aware, rounded system-message content with information, error and confirmation variants, hosted by a MahApps `CustomDialog`.
- `Views/Dialogs/NewGameDialogView.xaml` — Tutorial/Freeplay selection for new runs; Tutorial is selected by default and Escape/Cancel leaves the active session untouched.
- `Views/Dialogs/ActiveActivityDialogView.xaml` — focused-activity dialog content bound live to `ActiveActivityViewModel`: matrix rain (reused `MatrixRainSurface` from the startup page) over a dimmed background with the Stop/Background panel on top; Escape acts as Background.
- `NullByte.Presentation/Views/` — feature-organized WPF views.
- `NullByte.Presentation/ViewModels/` — presentation projections and interaction commands.
- `ViewModels/Editor/` and `Views/Editor/` — the full-window builtin editor (shell-level page, see `EDITOR_SPECIFICATION.md`): `EditorWorkspaceViewModel` owns tabs/navigation/find/save-as/guarded-close; `EditorDocumentViewModel` owns per-tab buffer, identity and dirty state; `ExplorerViewModel` is the lazy per-server tree. `EditorSurfaceView` hosts one AvalonEdit control swapping per-document `TextDocument`s (C# highlighting for `.cs`, plain otherwise), with theme-aware syntax colors, find/replace and asynchronous Roslyn completion (dot trigger, Ctrl+Space, filtering, commit/dismissal and stale-response protection). The workspace view also hosts the RAM pill/panel (server usage + measured script cost via `IScriptLauncher`, analysing the active in-memory buffer with debounced updates while resolving `#include` dependencies from the origin-server VFS), Run/Stop quick actions (save-then-run with per-document threads/args, structured `ScriptDiagnosticInfo` results), documents saving back to their origin server (tab headers `<server>:<filename>`; the Explorer itself only browses the connected server), changed-on-disk tab badges driven by `FileChangedEvent`, and the Problems/Output bottom panel (per-document diagnostics, diagnostic goto-line, collapsible/resizable). The former Workspace `EditorViewModel`/`EditorView` (M7.5) was removed; Workspace menu *Editor* and terminal `edit` now navigate to the editor page.
- `ViewModels/Workspace/Activities/` and `Views/Workspace/` — separate Work, Study, Training and Crime pages, shared page lifecycle with event-driven refresh (pages reload their configuration on `ActivityConfigurationChangedEvent` and read per-tick values such as work reputation from the dynamic view), facility/course cards. A focused activity opens the blocking `ActiveActivityDialogView` dialog (driven by `ActiveActivityViewModel` from the dynamic view's activity mode/lifecycle), while a background activity appears only as a compact heading with a Focus button and details tooltip in the stats area. The pages consume structured Core query DTOs and submit typed Core commands. `WorkspaceMenuViewModel` derives page-entry visibility from the active `GameDynamicView.AvailableCapabilityIds`: Botnet (`botnet.inspect`), Cloud Servers (`cloud.inspect`), Work (`activities.work`), Study and Training (`activities.learn`), Crime (`activities.crime`), Factions (`factions.inspect`) and Augmentations (`augmentations.inspect`). `WorkspaceViewModel` initializes this projection from the current view and updates it from the active game's view stream, so locked pages are absent from the workspace menu until unlocked.
- `ViewModels/Workspace/NetworkMapPageViewModel.cs` and `Views/Workspace/NetworkMapPageView.xaml` — the combined tactical graph / recon list network map (see `NETWORK_MAP_SPECIFICATION.md`): a full-window shell temporary page (Editor-style top bar; Back returns to the suspended workspace) gated by the `network-map` program. The view model derives symmetrised adjacency, current-server BFS hops/shortest paths, the search/filter/sort projection, shared selection and Connect eligibility from `GetNetworkOverviewQuery` DTOs only. The graph surface is a read-only Nodify editor (custom node/connection templates, invisible edge connectors, built-in minimap) with VM-computed barycentre layered layout, stable ranks and an unreachable-server tray; the recon list is a virtualised `ListBox` sharing selection and the inspector (including its home-anchored mini-map) with the graph.
- Editor persistence is submitted through `IGameSession.Current` as typed Core commands; Presentation does not access Domain or the VFS directly. An opened document retains its originating game-session and server identity plus its last-observed modification timestamp. Opening is rejected if the session changes during the read; saving is rejected after a session/server change or external file modification (unless the path is changed to save a copy via the inline save-as bar). The editor workspace singleton is resolved eagerly in `App.ConfigureServices` so terminal `edit` requests are handled even before the page is first visited, is exempt from shell navigate-away disposal, and guards application close when tabs are dirty.
- `NullByte.Presentation/Resources/` — themes, shared styles and view templates.
- `NullByte.Presentation.Tests/` — presentation behavior and integration tests, including pending completion selection and Escape dismissal.

The debug panel also provides a playtesting money control: an amount field and button submit the typed `AddPlayerMoneyCommand` (`Gameplay/AddPlayerMoneyCommandHandler.cs`) through the mailbox as `Actor.Ui`, so Presentation never mutates Domain state directly. The terminal view model projects the Core terminal session and forwards input and completion requests. It implements caret-aware completion with Tab/Shift+Tab navigation. Opening or cycling a multi-match list changes only the highlighted suggestion; Enter or double-click applies it, while Escape dismisses the list without changing the command input. A single unambiguous suggestion is applied automatically. Accepted completions add a trailing separator when needed, and the selected suggestion remains visible during keyboard navigation. Up/Down browse session-only command history, with consecutive duplicate suppression and restoration of unfinished input. The terminal view displays contextual suggestions beneath the input and receives keyboard focus while the suggestion list is active. The view model adapts `OutputAdded`, `OutputCleared` and `OperationStateChanged` to Rx observables, merges them into one UI-update stream and observes that stream on the WPF dispatcher. Its `CompositeDisposable` owns the event subscriptions. The workspace statistics view model similarly merges active-session dynamic `IGame.Views` notifications with terminal output notifications and schedules refreshes on the WPF dispatcher. The debug panel and shell pause control also resolve the current session instead of retaining a clock or game instance across replacement. The debug panel is hosted once by the shell (`ShellWindow`/`ShellViewModel` own the drawer and the Ctrl+B toggle) as a right-aligned overlay over the current page, rather than by each page view; the toggle is gated to pages implementing `IDebugPanelHost` (Workspace and Editor), is disabled on Startup/Settings, and navigating away from a host page hides an open panel. While open, a green-tinted scrim (`OverlayScrimBrush`, per theme) covers the page behind the drawer (a left click outside the drawer also hides it); the drawer slides in from the right edge without resizing page columns. It also hosts the Replay Startup command (moved from the workspace menu), which navigates to `StartupViewModel` via `INavigationService`. Both view models are registered as application singletons so the DI container disposes their subscriptions at shutdown. `OutputLines` remains an `ObservableCollection<TerminalLineViewModel>` for WPF collection binding, and CommunityToolkit.Mvvm remains responsible for property-change notification and commands. The Core dispatcher submits typed commands through `IGame`; asynchronous operation results are appended through the terminal session output contract. The terminal observes the asynchronous dynamic `IGame.Views` stream and tracks only operations owned by the terminal actor. While a manual timed operation is active, command input is read-only and command submission is blocked, while Ctrl+C remains available to cancel terminal-owned operations. A compact progress panel slides into view above the input line and labels the active operation type (for example, HACK or ANALYZE). Script-owned operations do not block terminal interaction.

See `WPF_CONVENTIONS.md` for view, view-model, namespace and resource conventions.

## Shared script language service

- `NullByte.Core/Scripting/IScriptLanguageService.cs` — editor-neutral language-intelligence contract and DTOs: source/document identity, caret/version, included-source snapshot, completion edits, Quick Info, signature/parameter help and definition locations.
- `NullByte.Scripting/Compilation/ScriptCompilationEnvironment.cs` — shared Roslyn parse/compilation options and metadata references used by both compilation and language intelligence.
- `NullByte.Scripting/Compilation/ScriptSourceGenerator.cs` — common player-script wrapper generation with mappings between generated Roslyn positions and the original source buffer.
- `NullByte.Scripting/LanguageService/ScriptLanguageService.cs` and `ScriptLanguageIntelligence.cs` — Roslyn Workspaces/Features completion, Quick Info, signature-help and definition implementation. It works only from the request's unsaved source and included-file snapshot; it does not read the VFS or execute scripts.
- `NullByte.Scripting/LanguageService/ScriptSourceSnapshotProvider.cs` — resolves recursive `#include` dependencies through typed Core queries; same-server open editor buffers override disk contents.
- `NullByte.Presentation/App.xaml.cs` — singleton registration and asynchronous warm-up. `EditorWorkspaceViewModel` supplies the exact buffer/version and origin-server include snapshot to all language requests; `EditorSurfaceView` adapts completion to AvalonEdit and presents Quick Info/signature help tooltips plus F12 go-to-definition.
- `NullByte.Scripting.Tests/LanguageService/ScriptLanguageServiceTests.cs` — ScriptApi completion, included-file completion, incomplete-expression, Quick Info, signature-help and included-file definition coverage.

## Tests and development

Use `DEVELOPMENT.md` for restore/build/test/format commands and test conventions. Every test project keeps reusable setup in its own `Infrastructure/` folder. Test method names follow `MethodName_StateUnderTest_ExpectedBehavior`.

Relevant test locations:
- `NullByte.Core.Tests/GameRuntime/` — timed operation lifecycle, hack command completion/cancellation, initial game factory, session replacement/disposal and observable stream delivery guarantees.
- `NullByte.Core.Tests/Terminal/` — terminal session output delivery, dispatcher rebinding after game replacement, command-registry and parser tests, built-in command registration/exit behavior, and server-hostname completion tests.
- `NullByte.Infrastructure.Tests/Content/` — authored network adapter validation.
- `NullByte.Domain.Tests/` — domain invariants and simulation boundary.
- `NullByte.Content.Tests/` — authored content and validation.
- `NullByte.Infrastructure.Tests/Integrations/` — WebSocket host lifecycle, authentication, protocol negotiation, dispatch and connection-shutdown tests.
- `NullByte.Infrastructure.Tests/` — persistence/content adapter behavior.
- `NullByte.Presentation.Tests/` — WPF presentation and integration, including editor completion-request snapshot wiring.
- `NullByte.Scripting.Tests/` — Roslyn compilation, script execution, API behavior, awaited hack completion, script cancellation and active-session resolution.
- `Architecture.Tests/` — assembly dependency rules.
- `NullByte.Core.Tests/GameRuntime/` — tests for actor identity, command-result semantics, immutable snapshots, concurrent submissions, FIFO execution, dedicated owner-thread affinity, cancellation, asynchronous event delivery, snapshot stream coalescing/subscription/disposal/observer isolation, monotonic clock semantics, fixed-step scheduling, pause/resume, command ordering and failed-step behavior.
- `NullByte.Core.Tests/Infrastructure/ManualTimeProvider.cs` — deterministic monotonic time source for clock tests.

## Where to start

- WPF layout or behavior: inspect the relevant view, view model and presentation tests.
- Domain behavior: inspect the owning Domain type and its Domain.Tests.
- Persistence/content loading: inspect the Core contract, Infrastructure implementation and Infrastructure.Tests.
- New game runtime work: read `ARCHITECTURE.md` and the relevant milestone in `ROADMAP.md` before changing code. The current runtime implementation is the source of truth; `Version0_8` is a behavioral reference only.


## M7.6 — Botnet (implemented)

Botnet is a self-contained gameplay system and does not read or write progression or narrative state. It was introduced in M7.6 with an always-available menu entry; M8.2 subsequently gates that entry on the `botnet.inspect` capability (granted after the first script in Tutorial mode). Cloud Servers are explicitly deferred to M7.7.

- Domain owns the botnet, ordered nodes, upgrade limits, formulas, and passive-income simulation.
- Core exposes purchase and upgrade commands through the normal game command mailbox and publishes only botnet lifetime earnings in `GameDynamicView`. Botnet node count, production, node details and upgrade costs are queried through `GetBotnetStateQuery` on activation and after botnet commands; stable labels, descriptions and limits come from `GetBotnetConfigurationQuery`.
- Passive income is calculated from simulation elapsed time; there is no independent timer.
- The legacy Version0_8 balance is retained: 1.5 base money/second, 1,000 first-node cost, 1.85 node cost growth, initial upgrade costs 500 / 30,000 / 500,000, and caps of level 200, RAM 64, cores 16.
- Botnet purchases and earnings use the existing decimal player-money balance; formula values remain double for parity with the legacy formulas and are converted at the command/simulation boundary.
- Save format v6 introduced persisted ordered node stats and lifetime earnings. Save format v7 extends it with activity progress and company employment/reputation; migrations preserve v6 botnet state.
- Presentation provides a dedicated Botnet page within the existing workspace content area. Its menu entry is now capability-gated by M8.2.

Out of scope: Cloud Servers, botnet scripting APIs, narrative content, progression integration, and a general-purpose progression/modifier framework.

## M7.8 — Work, Study, Training and Crime (implemented)

The legacy-authored activity catalogue supplies eight courses, four facilities, three companies/career trees and six crimes. The simulation advances activities on the existing fixed timestep. `StartActivityCommand`, `StopActivityCommand` and `SetActivityModeCommand` enforce the global activity lifecycle; activity configuration/state use typed Core queries. Crime chance is recalculated at each attempt, and save restoration sets active work to background while preserving accumulated progress. The workspace menu has a separate entry for each activity area. The activity pages retain their own selection and refresh state while active. Presentation shows a focused activity as a blocking MahApps dialog (Stop and Background buttons, Escape as Background, matrix-rain backdrop) for exactly as long as the dynamic view reports it active and focused; it closes automatically when the activity is stopped, completes, leaves focused mode, or the session is replaced. A background activity is shown only in the stats area as its name heading, a Focus button that re-enters focused mode, and live details on hover. There is no workspace-wide activity bar.

## M7.9 — Factions and Faction Work (implemented)

The authored faction and augmentation catalogues are loaded through the content manifest and mapped into Domain progression state. The Factions workspace page evaluates invitations, shows membership and reputation/favor, enforces enemy-faction restrictions and starts Hacking, Field or Security work. Faction work awards weighted skill experience and reputation, not money.

The Augmentations workspace page exposes the full catalogue, including offers locked by faction membership, and shows eligibility, prerequisites, effects, prices and the ordered purchase queue. Core purchase handling applies the legacy queue and repeatable price growth, checks reputation without spending it, deducts money and queues purchases without applying effects. Save snapshots preserve invitations, membership, faction reputation/favor, installed levels, queue order and installation count; older saves default these optional fields to empty state. Installed augmentation effects are combined multiplicatively into an immutable Domain modifier snapshot, with repeatable levels exponentiated and queued/unknown definitions ignored. The same snapshot is supplied to skill, server-operation, activity, botnet and simulation formulas; skill experience, hacking chance/speed/money/growth, job salary/reputation, crime success/rewards, faction reputation and botnet production/costs use their corresponding effects. Default content includes the Test Lab faction and Test Augmentation for the purchase path. Prestige installation starts a fresh runtime rather than mutating the active GameState. It installs every queued purchase, increments the installation count, converts current-run reputation into discrete favor using the authored 500 base / 1.02 growth thresholds, and retains installed augmentation levels, purchased programs and home-server files/directories (including timestamps). Other run state is taken from a fresh authored game. The replacement autosave is written before the active session is swapped; failed persistence leaves the current runtime active. M8 supplies the progression/capability runtime and narrative systems, including the Core journal-guide projection and its WPF Briefing Path page (DECISIONS ##52).


## M7.7 — Cloud Servers (implemented)

Cloud servers are ordinary `Server`s with `IsCloudServer` set. Domain owns `CloudServerFormulas` (tiers 8–256 GB, purchase and RAM-upgrade pricing from the authored balance values) and `Server.UpgradeRam`; `Network.RenameServer` provides rename-by-identity. Core owns `PurchaseCloudServerCommand`, `UpgradeCloudServerCommand` (next tier), `RenameCloudServerCommand` and `GetCloudServersQuery`, registered in `GameFactory`. Save format v9 persists `IsCloudServer` per server; the v8-to-v9 migration defaults existing servers to non-cloud. Presentation provides `CloudServersPageViewModel`/`CloudServersPageView`; M8.2 gates its workspace menu entry and typed actions using the authored `cloud.inspect`, `cloud.purchase` and `cloud.manage` capabilities. Legacy terminal commands, network-map markers and per-server used-RAM accounting remain out of scope.

### Autosave and application preferences

- `NullByte.Presentation/Services/AppSettings.cs` defines the persisted application preferences, including independent periodic-autosave and startup/shutdown-save switches. `JsonSettingsStore` keeps them in the application settings file, separate from game saves.
- `AutosaveService` owns startup restoration, the periodic five-minute loop, status reporting and the final shutdown save. `App.xaml.cs` applies the two preferences during composition/startup and retains the safety rule that a failed restore must not be overwritten during that application run.
- `SettingsViewModel` and `SettingsView.xaml` expose the preferences. `AutosaveServiceTests` verifies that periodic and shutdown writes can be enabled independently; settings tests cover defaults and persistence.
- `AutosaveService.Configure` applies periodic-autosave and shutdown-save preference changes immediately (a periodic attempt already in progress may finish); the startup-restore preference takes effect at the next launch, the shutdown-save preference is read when the session begins disposal, and a failed final save is retained as `ShutdownSaveError` and shown before close. A failed startup restore blocks automatic writes for the whole run regardless of later preference changes.

## Authored balance configuration

- `Content/balance.json` contains all gameplay tuning values previously initialized in `Domain.Gameplay.BalanceConfig`.
- `Content/manifest.json` references the file through its `balance` entry.
- `Content/Balance/BalanceConfigContentDefinition.cs` and `BalanceConfigContentValidator.cs` define and validate the authored numeric schema. `Core/Gameplay/Catalogs/IBalanceConfigProvider.cs` returns a Core-owned immutable `BalanceConfigDefinition`; Infrastructure resolves the manifest path and returns that DTO without referencing Domain. `GameFactory` maps it to Domain `BalanceConfig`.
- The WPF composition root registers the provider. `GameFactory` loads it once and shares the same configuration across skill, server-operation, botnet, activity and simulation formulas.
- Infrastructure tests copy the authored file and cover manifest resolution, missing/invalid data and path traversal.
