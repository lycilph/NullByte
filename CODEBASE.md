# NullByte Codebase Map

## Purpose

This file maps the repository as it exists on the new WPF development line. It is intentionally not a map of the previous console implementation. For the target architecture and future projects, see `ARCHITECTURE.md` and `IMPLEMENTATION_PLAN.md`.

## Current repository structure

```text
/
├── .github/workflows/       CI and wiki workflows
├── NullByte.slnx            solution
├── NullByte/                WPF application and presentation
│   ├── App.xaml             application resources and dictionary merge order
│   ├── App.xaml.cs          composition root and startup code
│   ├── Views/               feature-organized WPF views
│   ├── ViewModels/          feature-organized MVVM presentation projections
│   └── Resources/           themes, shared styles and view templates
├── NullByte.Core/           application-facing state and use cases
│   ├── Content/             Core-owned runtime content definitions and provider contract
│   ├── GameSessions/        game-session lifecycle, content-bound state factory and snapshots
│   ├── Persistence/         immutable save snapshots, save-store contract and save/load application service
│   ├── Simulation/          dedicated game thread, invocation API and game-time scheduler
│   ├── Threading/           game-thread synchronization context
│   ├── Terminal/            terminal session and command dispatch
│   └── Time/                game clock, fixed-step accumulator and fixed-step runner
├── NullByte.Infrastructure/ filesystem, persistence and content-loading adapters
│   ├── Content/             manifest loader and authored-to-runtime content adapter
│   └── Persistence/         current save DTOs, versioned JSON serializer, migration dispatcher and atomic file store
├── NullByte.Domain/         game state, player and networking model
│   ├── Networking/          Network, Server and ServerId
│   └── Simulation/          domain simulation contract and coordinator
├── NullByte.Domain.Tests/   domain invariant and state-transition tests
├── NullByte.Content/        authored network and progression definitions/validation
│   ├── Conditions/          typed, composable condition definitions and validation
│   └── Progression/         capabilities, systems, milestones and programs
├── NullByte.ScriptApi/      script-facing contract boundary
├── Architecture.Tests/      architectural dependency rules
├── NullByte.Content.Tests/  content validation tests
├── NullByte.Core.Tests/          application-layer tests (no WPF)
├── NullByte.Infrastructure.Tests/ infrastructure adapter tests (no WPF)
├── NullByte.Presentation.Tests/  WPF presentation and integration tests
├── NullByte.vscode/         separately maintained VS Code extension
├── Scripts/                 repository scripts (format verification)
├── wiki/                    wiki source/reference documents
├── IMPLEMENTATION_PLAN.md   rebuild plan and milestones
└── *.md                     project documentation and design references
```

The `src/` and `Test/` folders shown in the solution are virtual solution folders; they are not physical directories.

## .NET solution

The current solution contains the following projects:

| Project | Current responsibility |
|---|---|
| `NullByte` | WPF executable, presentation and composition root |
| `NullByte.Core` | Application-owned terminal session, game-session lifecycle, command dispatch, game-time primitives and save/load use cases |
| `NullByte.Infrastructure` | Versioned save serialization, atomic local save storage and authored-content loading |
| `NullByte.Domain` | Dependency-free runtime domain model: `GameState`, `Player`, `Networking.Network`, `Server` and `ServerId` |
| `NullByte.Domain.Tests` | Domain invariants, ownership and state-transition tests |
| `NullByte.Content` | Authored network and progression definitions, condition model and validation |
| `NullByte.ScriptApi` | Dependency-free script API boundary with the `IScriptApi` marker contract |
| `Architecture.Tests` | Architectural dependency rules |
| `NullByte.Content.Tests` | Network, condition and progression content validation tests |
| `NullByte.Core.Tests` | Application behavior and time primitives; no WPF dependency |
| `NullByte.Infrastructure.Tests` | Infrastructure assembly boundary and adapter behavior; no WPF dependency |
| `NullByte.Presentation.Tests` | WPF presentation behavior and integration with Core |

The WPF project targets `net11.0-windows`, enables WPF and uses CommunityToolkit.Mvvm. `NullByte.Core` targets `net11.0` and has no WPF dependency.

M3 introduced the first runtime domain model. `GameState` owns one `Player` and one `Network`; Domain also contains the synchronous `Simulation.IGameSimulation` contract and initial `GameSimulation` coordinator, which receives a state and explicit fixed-step duration without depending on Core time or threading types. `Player` owns the player's decimal `Money` balance; `Networking.Network` owns servers and undirected connections. `ServerId` is immutable and separate from the mutable hostname, with `Networking.Network` maintaining hostname lookup and uniqueness. Server runtime state currently includes decimal money/maximum money, security, RAM and root access. Core now contains M4 time primitives and a fixed-step scheduler loop. Content currently contains:

- Network, server and undirected connection definitions with intrinsic validation.
- A shared condition-definition tree with AllOf, AnyOf and Not composition, plus capability-available and milestone-completed leaves.
- Progression definitions for capabilities, systems, fact-triggered milestones and programs, with structural and cross-reference validation. Condition rules are restricted by use case: capability unlocks can depend on completed milestones, while program purchase conditions can also check capability availability.

These are authored definitions. There is no runtime evaluator, gameplay fact publisher or progression execution, and the fact vocabulary has deliberately not been invented before gameplay operations exist. Program ownership and effective capabilities are runtime concerns and are not implemented here. ScriptApi currently contains only `IScriptApi`. Infrastructure contains the v2 save serializer, an explicit v1-to-v2 migration that marks missing content identity as unknown, the atomic local file store, the manifest loader and the authored-network-to-runtime adapter. The loader reads the executable-adjacent `Content/` directory, validates the complete network/progression set and reports structured diagnostics. `GameRuntimeContentProvider` maps the validated network into Core-owned immutable definitions; Core then creates Domain state from those definitions. Progression content is loaded and validated but is not yet mapped into runtime state. The content manifest format remains v1. Manifest identity metadata is required, and referenced paths are constrained to the content directory; symbolic links and filesystem reparse points within that directory are rejected.

## WPF application

### Startup and shared resources

- `App.xaml` — application resource dictionary merge order.
- `App.xaml.cs` — composition root, saved-theme application and shell startup.
- `Views/Startup/StartupView.xaml` and its code-behind — full-content startup page hosted by the shell.
- `Views/Startup/MatrixRain.cs` and `MatrixRainSurface.cs` — legacy Matrix rain stream simulation and WPF rendering surface.
- `ViewModels/Startup/StartupViewModel.cs` — ordered, testable boot-message sequence.
- `ViewModels/Shell/ShellViewModel.cs` — selects the initial startup/workspace page and signals startup completion.
- `Views/Shell/ShellWindow.xaml.cs` — fades the startup page out, switches to the workspace and fades it in.
- `Resources/Themes/` — theme-specific brush definitions.
- `Resources/Styles/` — shared button, panel and typography styles.
- `Resources/Templates/ViewTemplates.xaml` — implicit view-model-to-view mappings.
- `AssemblyInfo.cs` — assembly-level attributes.

### Views and view models

Views and view models use separate top-level folders with matching feature subfolders:

- `Views/Shell/` and `ViewModels/Shell/` — application shell and current-view host.
- `Views/Startup/` and `ViewModels/Startup/` — startup page, Matrix rain and boot sequence.
- `Views/Workspace/` and `ViewModels/Workspace/` — workspace composition, menu, terminal and stats.
- `Views/Settings/` and `ViewModels/Settings/` — settings presentation, including the startup-animation preference.

See `WPF_CONVENTIONS.md` for folder, namespace, resource, template and responsibility conventions.

The terminal view keeps its terminal-line data template locally because that template is specific to the terminal transcript. `TerminalViewModel` projects the application-owned terminal session into bindable line models and forwards submitted input; it does not own the transcript or command dispatch.

## Application layer

`NullByte.Core/Terminal` contains the first application-owned capability:

- `ITerminalSession.cs` — terminal session contract, transcript notifications and command submission.
- `TerminalSession.cs` — prompt/transcript ownership and command coordination.
- `TerminalOutputEntry.cs` — presentation-independent output text and semantic kind.
- `ITerminalCommandDispatcher.cs` — command dispatch contract.
- `TerminalCommandDispatcher.cs` — initial `help`, `clear` and unknown-command behavior.
- `TerminalCommandResult.cs` — dispatch result, including transcript-clear behavior.

The project targets plain .NET and has no WPF dependency. The initial command set is intentionally independent of the future game runtime.

### Game time

`NullByte.Core` contains the game-thread and M4 timing foundation:

- `GameClock.cs` — measures elapsed game time using `TimeProvider`, with stopped, running and paused states and an adjustable `SpeedMultiplier` (default 1.0; zero freezes game-time advancement). Speed changes apply prospectively without losing elapsed time. It excludes time spent paused and does not advance game state.
- `FixedTimestepAccumulator.cs` — accumulates elapsed game time, exposes the number of complete pending steps and fractional remainder, and consumes complete steps only when requested. This allows catch-up work to be bounded without dropping backlog.
- `Time/FixedStepSimulation.cs` — processes fixed-duration simulation steps, bounded to five per update by default, while preserving pending backlog. It logs backlog/slow-update transitions, recovery and simulation failures.
- `Simulation/GameLoop.cs` — internal to Core; owns a dedicated background thread, starts/stops the clock, runs fixed-step updates and drains queued asynchronous continuations through `GameSynchronizationContext`. Its internal `IGameThread.InvokeAsync` contract is not exposed to Presentation or Infrastructure.
- `Simulation/GameScheduler.cs` — completes delays against processed simulation time, advancing only after successful fixed steps. Awaiting operations capture the game synchronization context and resume on the owner thread.
- `Threading/GameSynchronizationContext.cs` — queues cross-thread posts and drains only the batch present at the start of each tick; synchronous `Send` is deliberately unsupported.

`GameSessions/GameSession.cs` owns the active Domain state, selected content identity, `GameClock` and internal `GameLoop`. It loads Core-owned runtime definitions through `IGameRuntimeContentProvider`, creates and resets state on the game thread, invokes `Domain.Simulation.IGameSimulation.Advance` once per fixed step, exposes immutable snapshots, and supports pause, resume and speed control. Infrastructure implements the provider by adapting the validated authored network. Save snapshots and v2 save files retain `contentId` and `contentVersion`; restoration requires an exact match before replacing state or restoring clock values. V1 saves migrate with an unknown identity and are consequently rejected by a content-bound session. `Persistence/GameSaveService.cs` coordinates save/load operations through `IGameSaveStore`; the WPF composition root registers this service, the content loader and runtime-content adapter. Debug builds register `DeveloperToolsViewModel` and show save/load plus authored-content loading diagnostics beneath the workspace overview. The authored network currently defines the rooted 8 GB `home` server; the initial player balance remains 1,000 because player-start configuration is not yet authored. The initial `GameSimulation` validates its inputs but has no gameplay systems yet.

### Logging

Core depends only on Microsoft.Extensions.Logging.Abstractions; it does not select or own a logging provider. The WPF composition root configures the Debug provider at Debug level, which writes to the Visual Studio Output window during development. Game-loop warnings are emitted when complete steps remain pending or an update takes longer than its scheduler interval. A warning is emitted when the loop first falls behind, followed by an informational recovery message when it catches up. Simulation and scheduler failures are logged with their exceptions and rethrown. Routine updates are not logged individually.

## Script API

`NullByte.ScriptApi/IScriptApi.cs` defines the empty public marker contract for the future player-script API. It intentionally exposes no operations yet; those will be introduced when concrete script use cases and the runtime are designed. The assembly must remain independent of Domain, Core, Content and WPF.

## Tests

`NullByte.Core.Tests` covers terminal-session behavior, game-session creation/reset/pause/resume/speed/shutdown, authored-network initialization, content identity capture and compatibility failure atomicity, `GameClock` lifecycle and speed-multiplier behavior, fixed-timestep accumulation/backlog consumption, fixed-step scheduling, `GameSynchronizationContext` batching/thread verification, and dedicated game-thread invocation plus game-time delay continuations. The fixed-step runner tests are in `FixedStepSimulationTests.cs`. It targets plain `net11.0` and references only `NullByte.Core`. `NullByte.Presentation.Tests` covers Matrix rain, settings persistence, view-model projection and input behavior, and shell/startup routing. It targets `net11.0-windows` and references both the WPF application and Core for terminal-view integration. `NullByte.Content.Tests` covers network validation, condition-definition validation and progression-content validation without referencing WPF or Domain. `NullByte.Domain.Tests` covers player balance operations, server money invariants, network identity/hostname/connection behavior and GameState ownership. Its reusable condition and progression factories live under `Infrastructure/`. `Architecture.Tests` checks architectural dependency rules, including that ScriptApi remains independent and Infrastructure does not depend on Presentation, Domain or ScriptApi; Core and Domain must not depend on Infrastructure. Every test project uses a project-local `Infrastructure/` folder for reusable setup; keep one-off setup in the test class.

## VS Code extension

`NullByte.vscode/` is retained outside the .NET solution. It is not currently connected to the new WPF application. Its source includes the extension activation, protocol client, virtual filesystem, commands and language features from the previous integration. Treat it as a preserved reference until a new application-level integration contract is designed.

## Design and reference material

- `NullByte Game Design Document.md` — game vision, mechanics and design reference.
- `NARRATIVE.md` — narrative direction and story reference.
- `IMPLEMENTATION_PLAN.md` — cleanup decisions, target architecture and implementation milestones.
- `wiki/` — retained wiki material; check whether a page describes the old implementation before treating it as current guidance.

## Where to look by task

### WPF shell or layout

1. Relevant view in `NullByte/Views/<Feature>`.
2. Its view model in `NullByte/ViewModels/<Feature>`.
3. Shared resources in `NullByte/Resources`, merged by `App.xaml`.

### Presentation behavior

1. Relevant view model.
2. Bound view and view-model tests.
3. Shell code-behind for WPF-only transitions.

### Build, formatting or CI

1. `NullByte.slnx`.
2. `.github/workflows/ci.yml`.
3. `Scripts/check-formatting.ps1`.
4. `global.json` (test runner configuration).

### Future gameplay or architecture work

Start with `ARCHITECTURE.md` and the relevant milestone in `IMPLEMENTATION_PLAN.md`. Do not assume the previous legacy Core/ConsoleUI organization remains the target design.

## Context-loading rule

For a normal change, read:

1. `ARCHITECTURE.md`
2. The relevant section of this file.
3. The current implementation and its tests.
4. `DECISIONS.md` if an architectural choice is involved.
5. The relevant milestone in `IMPLEMENTATION_PLAN.md` for planned work.

Avoid loading the entire repository unless a cross-cutting investigation genuinely requires it.
