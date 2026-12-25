# Codebase Inventory

**Milestone:** M1 — Codebase inventory  
**Status:** Complete  
**Inspected ref:** master (the feature branch was created from this ref)

This inventory records the major implementation boundaries and entry points discovered during M1. It is an index for later diagrams, not a complete class catalogue.

## Project boundaries

| Project | Responsibility | Important areas |
|---|---|---|
| NullByte.Core | Authoritative game model and runtime-independent gameplay behavior: mutable game state, rules, commands, queries, events, immutable views, simulation and snapshot models. | Contracts/, Content/, Gameplay/, Persistence/, Runtime/, Views/ |
| NullByte.ScriptApi | Narrow public contract and immutable result/profile types exposed to player-authored scripts. | IScriptApi.cs and script result DTOs |
| NullByte.Scripting | Script compilation and hosting, collectible assembly loading, and adaptation of the script API to game commands/queries. | Compilation/, Adapters/, ScriptHost.cs |
| NullByte.Presentation | WPF application composition, UI, terminal, content loading, save/settings adapters and integration with Core and Scripting. | App.xaml.cs, Views/, ViewModels/, Terminal/, Content/, Persistence/, Infrastructure/ |

The former Domain and Infrastructure responsibilities are part of NullByte.Core; they are not separate current projects.

## Core organization

| Area | Role | Representative files |
|---|---|---|
| Contracts/ | Cross-boundary actor, command, query, result, event, clock and game/session contracts. | IGame.cs, IGameSession.cs, ICommand.cs, IQuery.cs, Actor.cs, GameEvent.cs |
| Content/ | Immutable authored-content definition records and content aggregate. | GameContent.cs, ProgramDefinition.cs, HardwareDefinition.cs |
| Gameplay/ | Feature-owned mutable state, messages, rules, formulas and snapshots. | Network/, Player/, Operations/, Programs/, Activities/, Chronicle/ |
| Persistence/ | Immutable game snapshot shape and validation support. | GameSnapshot.cs, SnapshotValidationContext.cs |
| Runtime/ | Game owner loop, synchronous engine, state composition, simulation and publication. | GameRuntime.cs, GameEngine.cs, GameState.cs, GameSession.cs |
| Views/ | Immutable published and query-result read models. | GameView.cs and feature-specific *Views.cs files |

GameEngine is partial, with feature-specific handlers in files such as GameEngine.Network.cs, GameEngine.Operations.cs and GameEngine.Persistence.cs. These are parts of one engine type, not independent runtime services.

## Presentation organization

- App.xaml.cs is the composition root. It creates content setup, GameRuntime, GameSession, the event-rule service, script host, save service, interface selection and terminal, then attaches them to the main view model.
- Terminal/ contains terminal parsing, command catalogue/dispatch, feature command adapters, completion and script-running integration.
- ViewModels/ owns presentation-facing state and interaction coordination.
- Views/ and shell-specific views render the UI.
- Content/ adapts authored JSON content into Core setup/catalogs.
- Persistence/ adapts save storage and runtime restoration.
- Infrastructure/ and Interface/ contain presentation-side dispatcher and interface-selection abstractions.

## Runtime entry points and boundaries

### Game lifecycle

- App.OnStartup creates the initial shell and startup view model.
- The startup reveal callback loads content and composes the active game services.
- GameSession forwards the IGame contract to the active runtime and can replace that runtime after a load.
- GameRuntime owns the dedicated game thread, command/query queue, clock coordination and published view/event streams.
- GameEngine owns mutable state and performs command/query handling, simulation advancement and immutable publication construction.

### Terminal command path

- CommandTerminal is the terminal facade and composition point for parser, formatter, dispatcher, command catalogue, handlers and script runner.
- Feature command adapters translate terminal input into Core commands/queries through IGame.
- Core handlers validate and mutate state on the game-owner thread; terminal-facing code consumes results and published notifications rather than directly mutating Core state.

### Script path

- ScriptCommands.RunAsync resolves a virtual path and loads script text using a Core query.
- ScriptRunner starts the run in the background, tracks active runs and turns output/diagnostics/results into terminal notifications.
- ScriptHost moves compilation and execution off the caller/UI synchronization context.
- ScriptCompiler parses C# with Roslyn, generates an async NullByteScript.Run(IScriptApi nb) entry point, compiles to an in-memory assembly and returns diagnostics or bytes.
- ScriptAssemblyLoader loads the assembly in a collectible load context, invokes the generated entry point and unloads the context.
- ScriptApiAdapter maps the script-facing API to Core queries/commands using Actor.Script(scriptId); timed operations use OperationWaiter.
- NullByte.ScriptApi/IScriptApi.cs is the public surface available to player scripts.

### Persistence path

- Core exposes snapshot capture through a query and owns snapshot data/validation.
- Presentation owns save-file I/O and constructs a replacement runtime from a validated snapshot.
- GameSession.Replace switches consumers to the replacement runtime and disposes the previous runtime.

## First-pass component relationship map

This is a project/boundary map, not yet a full dependency graph. Later milestones will expand internal responsibilities and distinguish direct calls, events and data dependencies.

~~~mermaid
flowchart TB
    subgraph Presentation["NullByte.Presentation — WPF / adapters"]
        UI["Views and ViewModels"]
        Terminal["Terminal and command adapters"]
        Composition["App composition root"]
        Content["Content and save adapters"]
    end

    subgraph Scripting["NullByte.Scripting"]
        Host["ScriptHost"]
        Compiler["Roslyn ScriptCompiler"]
        Loader["ScriptAssemblyLoader"]
        Adapter["ScriptApiAdapter"]
    end

    API["NullByte.ScriptApi — IScriptApi"]
    subgraph Core["NullByte.Core"]
        Session["GameSession"]
        Runtime["GameRuntime — owner thread / mailbox"]
        Engine["GameEngine — mutable state / handlers"]
        State["Gameplay state and rules"]
        Views["Immutable views and events"]
        Snapshot["Snapshot model and validation"]
    end

    Composition --> Content
    Composition --> Session
    Composition --> Host
    Composition --> Terminal
    UI --> Session
    Terminal --> Session
    Terminal --> Host
    Host --> Compiler
    Host --> Loader
    Loader --> API
    Host --> Adapter
    Adapter --> API
    Adapter --> Session
    Session --> Runtime
    Runtime --> Engine
    Engine --> State
    Engine --> Views
    Engine --> Snapshot
~~~

## Source index

- [Existing architecture documentation](../ARCHITECTURE.md)
- [Core runtime](../../NullByte.Core/Runtime/GameRuntime.cs)
- [Game engine](../../NullByte.Core/Runtime/GameEngine.cs)
- [Session wrapper](../../NullByte.Core/Runtime/GameSession.cs)
- [Application composition root](../../NullByte.Presentation/App.xaml.cs)
- [Terminal script command](../../NullByte.Presentation/Terminal/Commands/ScriptCommands.cs)
- [Terminal script runner](../../NullByte.Presentation/Terminal/ScriptRunner.cs)
- [Script host](../../NullByte.Scripting/ScriptHost.cs)
- [Script compiler](../../NullByte.Scripting/Compilation/ScriptCompiler.cs)
- [Assembly loader](../../NullByte.Scripting/Compilation/ScriptAssemblyLoader.cs)
- [Script API adapter](../../NullByte.Scripting/Adapters/ScriptApiAdapter.cs)
- [Script API contract](../../NullByte.ScriptApi/IScriptApi.cs)

## Follow-up questions for later milestones

These are intentionally left for detailed diagrams rather than guessed in the inventory:

- Exact ordering and timing of event-rule matching relative to game-loop publication and subsequent rule commands.
- Detailed synchronization behavior around session replacement and observers.
- Complete simulation-step order and how each timed operation/activity participates.
- Exact script cancellation behavior across terminal cancellation, host cancellation, operation cancellation and application shutdown.
- Full content-loading and save/load failure paths.
