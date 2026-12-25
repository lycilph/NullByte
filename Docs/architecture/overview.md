# M2 — Architecture overview

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone gives two high-level views of the implementation: the compile-time project structure and the runtime composition/communication structure. It intentionally leaves the detailed game-loop, script compilation and script execution timelines to M5–M7.

## 1. Project structure and dependency direction

The project graph below represents project references, not every runtime call. Arrows point from the referencing project to the project it references.

```mermaid
flowchart TB
    subgraph Presentation["NullByte.Presentation — WPF application"]
        UI["Views and ViewModels"]
        Terminal["Terminal and command adapters"]
        Composition["App composition root"]
        Composition --> UI
        Composition --> Terminal
    end

    subgraph Scripting["NullByte.Scripting — script host"]
        Host["ScriptHost"]
        Compiler["Compilation / Roslyn"]
        Loader["Collectible assembly loader"]
        Adapter["ScriptApiAdapter"]
        Host --> Compiler
        Host --> Loader
        Host --> Adapter
    end

    subgraph ScriptApi["NullByte.ScriptApi — script-facing contract"]
        Contract["IScriptApi and immutable result/profile types"]
    end

    subgraph Core["NullByte.Core — game model and runtime"]
        Contracts["Contracts: IGame, commands, queries, actors, events"]
        Runtime["Runtime: GameSession, GameRuntime, GameEngine"]
        Gameplay["Gameplay state, rules, operations and content"]
        Views["Immutable game views"]
        Persistence["Snapshot model and validation"]
        Runtime --> Contracts
        Runtime --> Gameplay
        Runtime --> Views
        Runtime --> Persistence
        Gameplay --> Contracts
    end

    Presentation --> Core
    Presentation --> Scripting
    Scripting --> Core
    Scripting --> ScriptApi

    classDef presentation fill:#dbeafe,stroke:#2563eb,color:#1e3a8a
    classDef gameplay fill:#dcfce7,stroke:#16a34a,color:#14532d
    classDef orchestration fill:#f3e8ff,stroke:#9333ea,color:#581c87
    classDef support fill:#e5e7eb,stroke:#6b7280,color:#1f2937
    class UI,Terminal,Composition presentation
    class Host orchestration
    class Compiler,Loader,Adapter orchestration
    class Contract support
    class Contracts,Runtime,Gameplay,Views gameplay
    class Persistence support
```

### Project responsibilities

| Project | Architectural responsibility | Important boundary |
|---|---|---|
| `NullByte.Presentation` | WPF application, composition, view models, terminal interaction, UI dispatch, content and save-file integration. | Converts user/UI activity into calls against the game/session contracts; it does not own authoritative gameplay state. |
| `NullByte.Core` | Runtime-independent gameplay model, mutable game state, command/query handling, simulation, immutable views/events, and snapshot model/validation. | Owns authoritative game state and serializes access to it through the runtime. |
| `NullByte.Scripting` | Runs player scripts, compiles source with Roslyn, loads compiled assemblies, and adapts the script API to game commands/queries. | Scripts interact with the game through `IGame` and an actor identity, not by mutating Core state directly. |
| `NullByte.ScriptApi` | Public script-facing interface and data/result contracts. | Keeps the script-visible surface separate from Core implementation types. |

The dependency direction is deliberately asymmetric: Presentation and Scripting depend on Core; Scripting also depends on ScriptApi; ScriptApi has no project dependency. Core does not reference WPF or the scripting host.

## 2. Runtime composition and communication

The application composition root creates the runtime services after the startup view requests the game to be revealed. Long-lived consumers receive a `GameSession`, which forwards calls and observable streams to whichever `IGame` is currently active.

```mermaid
flowchart TB
    subgraph WPF["NullByte.Presentation — UI process"]
        App["App / composition root"]
        Shell["ShellWindow + MainWindowViewModel"]
        Terminal["CommandTerminal"]
        Rules["EventRuleService"]
        Scripts["ScriptHost"]
        Save["SaveGameService"]
        Interface["InterfaceSelectionService"]
        App --> Shell
        App --> Terminal
        App --> Rules
        App --> Scripts
        App --> Save
        App --> Interface
        Shell -->|user actions| Terminal
    end

    subgraph CoreRuntime["NullByte.Core — game runtime"]
        Session["GameSession / IGameSession"]
        Runtime["Active GameRuntime / IGame"]
        Engine["GameEngine"]
        State["GameState and gameplay state"]
        Published["GameView and GameEvent publication"]
        Session -->|forwards calls and streams| Runtime
        Runtime -->|owner-thread work| Engine
        Engine --> State
        Engine --> Published
        Published -.->|views and events| Runtime
    end

    Terminal -->|commands and queries| Session
    Rules -.->|subscribes to events; may submit rule commands| Session
    Scripts -->|IGame calls via adapter| Session
    Terminal -->|save/load commands| Save
    Interface -->|session and UI coordination| Session
    Session -.->|Current, Views, Events| Shell

    classDef presentation fill:#dbeafe,stroke:#2563eb,color:#1e3a8a
    classDef gameplay fill:#dcfce7,stroke:#16a34a,color:#14532d
    classDef orchestration fill:#f3e8ff,stroke:#9333ea,color:#581c87
    classDef support fill:#e5e7eb,stroke:#6b7280,color:#1f2937
    class App,Shell,Terminal presentation
    class Rules,Save,Interface support
    class Scripts orchestration
    class Session,Runtime orchestration
    class Engine,State gameplay
    class Published support
```

### Reading the runtime view

- `App` is the composition root. It creates the initial `GameRuntime`, wraps it in `GameSession`, and constructs the terminal, script host, event-rule service, save service and interface-selection service.
- `GameSession` implements `IGameSession`. Its command/query calls and `Current`, `Views`, `Events` and `Clock` access are forwarded to the active game. Replacing the active game allows consumers to retain the session abstraction across a load.
- `GameRuntime` implements `IGame`. It owns the dedicated game thread, command/query queue, wake signal, timing coordination and observable publication. The detailed loop is M5.
- `GameEngine` is the synchronous owner of mutable state. It handles commands and queries, advances simulation, and creates a publication containing an immutable `GameView` and the events emitted since the previous commit.
- `CommandTerminal` is the presentation-facing command facade. It coordinates terminal commands and delegates game operations through the session.
- `ScriptHost` is given the session as `IGame`. Script API calls are adapted to commands and queries; the script does not receive direct access to `GameEngine` or `GameState`. The detailed compile and execution paths are M6 and M7.
- `EventRuleService` consumes the session's event stream and can submit follow-up commands. Its exact ordering relative to publication and subsequent loop batches is intentionally deferred for verification in M5/M8.
- Save/load uses the Core snapshot contract and a Presentation-owned save service/runtime factory. The full persistence and replacement lifecycle is M10.

## 3. Boundaries this overview establishes

1. **Authoritative state:** Core's `GameEngine` owns mutable gameplay state. Presentation and scripts interact through `IGame` commands and queries.
2. **Read model:** consumers observe `GameView` snapshots and `GameEvent` notifications rather than sharing mutable state.
3. **Runtime indirection:** long-lived services depend on `GameSession`/ `IGame`, allowing the active runtime to be replaced without each consumer retaining a stale runtime reference.
4. **Script isolation boundary:** the script-facing API is a separate project; the adapter translates its calls into Core contracts using `Actor.Script(scriptId)`.
5. **UI boundary:** WPF composition and dispatch remain in Presentation. Core has no WPF dependency.

## 4. Source references

- [Application composition](../../NullByte.Presentation/App.xaml.cs)
- [Project references — Presentation](../../NullByte.Presentation/NullByte.Presentation.csproj)
- [Project references — Scripting](../../NullByte.Scripting/NullByte.Scripting.csproj)
- [Script API project](../../NullByte.ScriptApi/NullByte.ScriptApi.csproj)
- [Game contract](../../NullByte.Core/Contracts/IGame.cs)
- [Game session contract](../../NullByte.Core/Contracts/IGameSession.cs)
- [Game session implementation](../../NullByte.Core/Runtime/GameSession.cs)
- [Game runtime implementation](../../NullByte.Core/Runtime/GameRuntime.cs)
- [Game engine implementation](../../NullByte.Core/Runtime/GameEngine.cs)
- [Script host](../../NullByte.Scripting/ScriptHost.cs)
- [Script API adapter](../../NullByte.Scripting/Adapters/ScriptApiAdapter.cs)
- [Script compiler](../../NullByte.Scripting/Compilation/ScriptCompiler.cs)
- [Script assembly loader](../../NullByte.Scripting/Compilation/ScriptAssemblyLoader.cs)

## 5. Review notes and known limits

- These diagrams show the primary architecture and omit individual gameplay feature modules, UI subviews, persistence adapters' internal details and VS Code extension communication.
- The project graph describes direct project references. The runtime diagram describes the principal composition and call/notification paths; it is not a complete class diagram.
- The exact behavior of event-rule reactions, runtime replacement under concurrent observers, and shutdown/cancellation coordination requires deeper flow-level inspection in later milestones.
- The `GameEngine` partial files are one engine type, not independently composed runtime services.
