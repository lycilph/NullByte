
# NullByte Codebase Map

## Purpose

This file is a compact map of the repository. It answers **where to look first** when changing a feature; it is not intended to document every class.

## Top-level structure

```text
/
├── NullByte.slnx            solution (groups projects into virtual src/ and test/ folders)
├── NullByte.Content/        versioned authored game content
├── NullByte.ContentEditor/  WPF content authoring application
├── NullByte.Core/           game domain and rules
├── NullByte.Scripting/      Roslyn pipeline and script runtime
├── NullByte.Shell/          session and persistence lifecycle
├── NullByte.ConsoleUI/      console executable
├── NullByte.Editor/         external-editor server
├── NullByte.vscode/         VS Code extension (TypeScript)
├── NullByte/                minimal WPF shell
├── NullByte.*.Tests/        one test project per layer above (except vscode/WPF)
└── *.md                     README, ARCHITECTURE, CODEBASE, DECISIONS, DEVELOPMENT,
                             ROADMAP, todo, AIPrompts, Game Design Document
```

All projects are siblings at the repository root. The `src/` and `test/` folders exist only inside `NullByte.slnx`, not on disk.

The important architectural split is:

| Area | Responsibility |
|---|---|
| `NullByte.Content` | Versioned narrative and network content definitions and JSON project serializer |
| `NullByte.ContentEditor` | WPF MVVM authoring tool for narrative discoveries and the server network |
| `NullByte.Core` | Game domain, gameplay rules, simulation, VFS, persistence models, scripting API |
| `NullByte.Scripting` | Roslyn compilation, includes, RAM analysis, script runtime and language services |
| `NullByte.Shell` | Game session and persistence lifecycle |
| `NullByte.ConsoleUI` | Console executable, host lifecycle, commands and terminal UI |
| `NullByte.Editor` | External-editor server, protocol and adapters |
| `NullByte.vscode` | VS Code extension |
| `NullByte` | Minimal WPF shell; currently not part of the playable runtime composition |
| `NullByte.*.Tests` | Automated tests for the corresponding layers |

## Core

### Domain

Look in `NullByte.Core/Domain` for persistent game concepts:

- `GameState.cs` — root mutable game state.
- `Player.cs`, `PlayerSkills.cs` — player state, owned program IDs and skills.
- `Server.cs`, `Network.cs` — network/server world model.
- `VirtualFileSystem.cs`, `VirtualPath.cs`, `PathResolver.cs` — player files, folders and path handling.
- `Botnet.cs`, `BotnetNode.cs` — botnet state.
- `Domain/Activities/` — activity state and definitions (including `FactionWorkActivity`).
- `Domain/Progression/` — factions, augmentations and the modifiers they give: definitions and catalogs, `FactionState`, `AugmentationState`, `ModifierKind`.

### Gameplay services

Look in `NullByte.Core/Services` for operations over the domain:

- `ServerActions.cs` — Core implementations of `hack`, `grow`, `weaken` and `backdoor` actions, and of `nuke` and opening ports (`OpenPort`).
- `NetworkService.cs` — network operations.
- `Graph/NetworkGraphLayout.cs` — UI-independent BFS layering, barycentre crossing reduction and track assignment shared by network visualizations.
- `ActivityService.cs` — activity lifecycle and attempts.
- `CrimeAttempt.cs` — crime resolution.
- `BotnetService.cs` — botnet operations.
- `CloudServerService.cs` — cloud-server purchase, upgrade and rename operations.
- `ProgramService.cs` — player program ownership queries and purchases; definitions live under `Programs/` (`ProgramCatalog`, and `PortCatalog` for the ports the port programs open).
- `CloudServerOperationResult.cs` — cloud-server operation results.
- `FactionService.cs` — invitations, joining, faction work and donations.
- `AugmentationService.cs` — augmentation offers and purchases (bought augmentations are queued).
- `PrestigeService.cs` — builds the state of the next run when augmentations are installed.
- `WorkingDirectory.cs` — current-directory/path behavior.

New gameplay rules go here (or in formulas/systems), not in adapters. See `ARCHITECTURE.md`.

### Formulas

The formula areas contain deterministic calculations for server operations, networking, skills, botnets, activities, crimes, favor and augmentation prices (`ProgressionFormulas`).

`PlayerModifiers` (an `IModifierSource`) holds the multipliers the installed augmentations give; `FormulaSet` passes it to the formulas that apply them.

When changing balance, first locate the existing formula rather than embedding a new calculation in a caller.

### Simulation, threading and time

- `Simulation/GameLoop.cs` — main simulation loop.
- `Simulation/IGameThread.cs` — game-thread abstraction.
- `Threading/GameSynchronizationContext.cs` — game-thread dispatch.
- `Time/IGameClock.cs` — game-time abstraction.
- `Time/RealGameClock.cs`, `FakeGameClock.cs` — real/test clocks.
- `Time/GameScheduler.cs` — scheduled game-time work.
- `Systems/ActivitySystem.cs`, `BotnetSystem.cs` — recurring simulation systems.

Game-thread ownership rules are in `ARCHITECTURE.md`.

### Core scripting API

Look in `NullByte.Core/Scripting` for the public API exposed to player scripts:

- `INullByteApi.cs`, `NullByteApi.cs`
- file and botnet APIs
- activity APIs
- cloud-server APIs (`INullByteCloudApi`, `NullByteCloudApi`) and their result/info DTOs
- read-only faction and augmentation APIs (`nb.Factions`, `nb.Augmentations`: `INullByteFactionsApi`, `INullByteAugmentationsApi`, `Scripting/Progression/`)
- `IScript.cs`, `IScriptOperations.cs`
- process information/state
- `RamCostAttribute.cs`

### Persistence and world data

- `Persistence/SaveGame.cs` — versioned save representation.
- `Persistence/SaveGameMapper.cs` — live state ↔ save model.
- `Persistence/SaveGameSerializer.cs` — serialization.
- `Persistence/SaveMigration.cs` — migration abstraction.
- `Persistence/Migrations/` — version-to-version migrations (`VnToVm`); the highest number is the current save version.
- `NullByte.Content/network/network.json` — authored initial network definition; `NetworkContentFactory` maps it to the runtime world model.
- `Data/activities.json` — activity definitions.
- `Data/factions.json`, `Data/augmentations.json` — faction and augmentation definitions (`World/ProgressionCatalogLoader.cs` validates them).
- `InitialGameStateFactory.cs` — initial world construction.

## Scripting

### Compilation and analysis

Look in `NullByte.Scripting/Compilation`:

- `ScriptCompiler.cs` — Roslyn compilation.
- `ScriptSourceGenerator.cs` — generated script wrapper/source.
- `ScriptRamAnalyzer.cs` — RAM analysis.
- `ScriptSecurityAnalyzer.cs` — sandbox checks: banned APIs (NB1007), blocking APIs (NB1008) and loops that never yield (NB1009).
- `ScriptDiagnostic.cs` — script diagnostics.
- `IncludeScanner.cs`, `IncludeResolver.cs` — include handling.
- `SourceSnapshot.cs` — immutable source input for background work.

### Runtime

Look in `NullByte.Scripting/Runtime`:

- `IScriptService.cs`, `ScriptService.cs` — compile/start/restore and RAM coordination.
- `ScriptRunner.cs` — execution.
- `ScriptProcess.cs` — process state.
- `ScriptProcessManager.cs` — running-process tracking.
- `ServerSourceProvider.cs` — source lookup.

### Loading and language services

- `Loading/ScriptAssemblyLoader.cs`, `ScriptLoadContext.cs` — assembly loading/isolation.
- `LanguageService/ScriptLanguageService.cs` — editor-facing language features.

## Shell and console

### Shell

`NullByte.Shell` owns the game session and persistence lifecycle:

- `GameSession.cs`
- `Persistence/SaveManager.cs`
- `Persistence/AutosaveService.cs`
- `Persistence/ISaveStore.cs`
- `Persistence/FileSaveStore.cs`

### Console host

`NullByte.ConsoleUI` contains:

- `Program.cs` — executable entry point.
- `GameHost.cs` — runtime composition and session ownership.
- `HostRequest.cs`, `HostRequestMailbox.cs` — host-level lifecycle requests.
- command groups for action, activity, botnet, dark-web/program acquisition, debug, file, network, persistence, player, script and system operations.
- `Terminal/` — the console terminal. `ThreadSafeConsoleTerminal` is the thread-safe front and the UI loop; its pieces are `TerminalState` (what the loop owns), `TerminalRequests` (changes posted from other threads), `LineEditor`, `OutputHistory`, `FullScreenController`, `TextEditor` and `TextBuffer` (the nano-style editor behind the `edit` command, run as a mode of the terminal), `TerminalRenderer` and `ITerminalConsole`/`SystemConsole` (the only code that touches `System.Console`). Completion, input history, hotkeys and live panels live beside them. Command hotkeys are declared with command definitions and dispatched through the normal command loop.
- `Terminal/MatrixRain.cs` — shared Matrix rain animation used by the boot sequence and full-screen terminal views.
- `NetworkMap/NetworkMapLayout.cs` adapts the shared Core graph layout to console character-cell geometry; `NetworkMapRenderer.cs` routes and draws orthogonal connections; `NetworkMapController.cs` opens the full-screen map and initially focuses the current server. The `network` command opens or refreshes it, and Ctrl+M invokes that same command.
- `Dialogue/DialogueController.cs` owns the interactive SYSTEM channel; `DialogueLayout.cs` wraps and centres the conversation as one block; `DialogueRenderer.cs` builds the full-screen view with the selected option highlighted. The `system` command opens it; arrows move the selection, Enter or 1–9 activate it, and Escape closes it.
- configuration under `Configuration/`.
- `Startup/MatrixRainBootScreen.cs` renders boot-sequence text over the Matrix rain background.
- the startup sequence under `Startup/`; it renders boot progress while required compiler and (when enabled) editor language-service warm-ups run, and completes before the interactive terminal takes ownership of the console.

Load/reset/shutdown go through `HostRequestMailbox` (see `ARCHITECTURE.md`, Host lifecycle).

## Content authoring

- `NullByte.Content/` — versioned content project and authored narrative/network JSON definitions.
- `NullByte.ContentEditor/` — WPF MVVM content editor; Nodify handles server graph interaction and the shared Core graph layout supplies initial placement.
- `NullByte.ContentEditor.Tests/` and `NullByte.Content.Tests/` — editor and content serialization tests.

## External editor

`NullByte.Editor` contains:

- `EditorServer.cs` — WebSocket server.
- `EditorProtocol.cs` — JSON protocol.
- `EditorConnection.cs`, `EditorConnectionFile.cs` — connections.
- `EditorFileService.cs` — file operations.
- `EditorToken.cs` — authentication.
- `IExternalEditorStatus.cs`, `ExternalEditorStatus.cs`, `ExternalEditorConnectionInfo.cs` — narrow status model.

The editor crosses into the game through the same services used by the game itself.

## VS Code extension

`NullByte.vscode/src` contains:

- `extension.ts` — extension activation and dependency wiring.
- `connection.ts` — connection-file path resolution and validation.
- `client.ts` — editor protocol client.
- `commands.ts` — command class and command behavior.
- `argumentParser.ts` — shell-style script argument parsing.
- `codeLens.ts` — run and RAM-cost actions.
- `filesystem.ts`, `paths.ts` — virtual filesystem/path mapping.
- `status.ts` — connection/status UI.
- `diagnostics.ts` — diagnostics.
- `completion.ts`, `hover.ts`, `signature.ts`, `definition.ts` — language features.

## Where to look by feature

### Nuke and ports

1. `Domain/Server.cs` (`Ports`, `RequiredPorts`, open ports), `Programs/PortCatalog.cs`, `Programs/ProgramCatalog.cs`.
2. `Services/ServerActions.cs` (`Nuke`, `OpenPort`, `OpenAvailablePorts`); script API `OpenPort`, `GetServerPorts`, `GetServerNumPortsRequired`.
3. `Data/initial-network.json` (per-server ports), `World/NetworkLoader.cs`.
4. `ConsoleUI/Commands/Groups/ActionCommands.cs` (`openport`), `NetworkCommands.cs` (`analyze` lists ports).
5. Persistence: `ServerSave` ports fields and `V12ToV13Migration.cs`.

### Hack / grow / weaken / backdoor

1. Core domain/server model.
2. `NullByte.Core/Services/ServerActions.cs` for the shared action implementations.
3. Relevant formula.
4. `NullByte.ConsoleUI/Commands/Groups/ActionCommands.cs` for manual console actions and Ctrl+C cancellation; script API adapters for scripted actions.
5. Corresponding Core and ConsoleUI tests.

### Activities

1. `Domain/Activities/`.
2. `ActivityService.cs`.
3. `Systems/ActivitySystem.cs`.
4. Activity formulas/data.
5. `NullByte.Activities` scripting API.
6. Focused/background tests.

### Factions, augmentations and prestige

1. `Domain/Progression/`, `Domain/Activities/FactionWorkActivity.cs`.
2. `FactionService.cs`, `AugmentationService.cs`, `PrestigeService.cs`, `Systems/FactionSystem.cs`.
3. `Formulas/ProgressionFormulas.cs`, `Formulas/PlayerModifiers.cs`, work rates in `ActivityFormulas.cs`.
4. `Data/factions.json`, `Data/augmentations.json`.
5. `ConsoleUI/Commands/Groups/FactionCommands.cs`, `AugmentationCommands.cs`; `HostRequest.Install` in `GameHost.cs`.
6. Persistence: `SaveGame.cs` (`FactionsSave`, `AugmentationsSave`) and `V11ToV12Migration.cs`.

### Scripts

1. `Compilation/`.
2. `Runtime/`.
3. Core scripting API.
4. Script-related tests.

### Includes

Start with `IncludeScanner.cs`, `IncludeResolver.cs` and `SourceSnapshot.cs`, then inspect compiler/runtime tests.

### Files and folders

Start with `VirtualFileSystem.cs`, `VirtualPath.cs`, `PathResolver.cs`, then the editor file service and console file commands.

### Servers and cloud infrastructure

Start with `Domain/Server.cs`, `Domain/ServerId.cs`, `Domain/Network.cs`, then `Services/CloudServerService.cs` and `Formulas/CloudServerFormulas.cs`. The console adapter is under `NullByte.ConsoleUI/Commands/Groups/CloudCommands.cs`; the player-script surface is under `NullByte.Core/Scripting`.

### Persistence

Start with `SaveGame.cs`, `SaveGameMapper.cs`, `SaveGameSerializer.cs`, `SaveMigration.cs` and the relevant migration. Then inspect `SaveManager` and migration/golden-file tests.

### Game lifecycle

Start with `GameHost.cs`, `HostRequestMailbox.cs`, `GameSession.cs` and `SaveManager.cs`.

### Editor integration

Start with `NullByte.Editor/EditorServer.cs`, then the protocol/client and the relevant Core/Scripting service.

## Context-loading rule

For a normal change, the useful working set is:

1. `ARCHITECTURE.md`
2. The relevant section of this file.
3. The current implementation files.
4. The corresponding tests.
5. `DECISIONS.md` if an architectural choice is involved.

Avoid loading the entire repository unless a cross-cutting investigation genuinely requires it.
