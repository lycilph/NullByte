# M3 — Component breakdown

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone decomposes the project-level architecture into the main implementation components, their responsibilities, and the boundaries between them. It describes the code as it exists; it does not imply that every folder or feature area is an independently composed service.

## 1. Core runtime components

The Core runtime has a small orchestration spine. `GameSession` provides replaceable indirection, `GameRuntime` owns the game thread and public asynchronous boundary, and `GameEngine` owns synchronous state transitions and publication preparation.

```mermaid
flowchart TB
    Consumers["Presentation, scripting and other IGame consumers"]
    Session["GameSession"]
    Runtime["GameRuntime"]
    Queue["Command/query mailbox"]
    Engine["GameEngine"]
    State["GameState"]
    Features["Feature state objects"]
    Views["GameView factory"]
    Publication["GamePublication"]
    Streams["Current / Views / Events"]

    Consumers -->|IGame calls| Session
    Session -->|forwards to active IGame| Runtime
    Runtime -->|enqueue work| Queue
    Queue -->|execute on owner thread| Engine
    Engine -->|reads and mutates| State
    State --> Features
    Engine -->|builds immutable view| Views
    Views --> Publication
    Engine -->|commits pending events| Publication
    Publication -->|publish| Streams
    Streams -.->|observable notifications| Consumers
```

### Component responsibilities

| Component | Responsibility | Does not own |
|---|---|---|
| `GameSession` | Implements `IGameSession`; forwards calls and observable access to the active `IGame`; replaces and disposes the previous runtime. | Gameplay state or command handling. |
| `GameRuntime` | Implements `IGame`; owns the dedicated game thread, work queue, wake signal, timing coordination, and observable streams. | Gameplay rules or mutable state directly. |
| `GameEngine` | Synchronously dispatches commands/queries, advances simulation, coordinates feature state, accumulates events, and creates committed publications. | UI concerns, script hosting, filesystem save I/O. |
| `GameState` | Aggregates authoritative mutable state and immutable setup/content/configuration references; captures a snapshot. | Thread scheduling or external publication. |
| Feature state classes | Hold state for a gameplay area, such as network, player, files, operations, activities, companies, factions, hardware, programs, augmentations and chronicle. | Independent runtime threads or public service lifecycles. |
| `GamePublication` | Carries the newly created `GameView` and immutable event batch across the engine/runtime boundary. | Long-lived state. |

### GameEngine feature slices

`GameEngine` is declared as a partial class. The feature-specific files are code organization for one engine type, not a set of independently injected handlers or services.

| Partial file group | Main responsibility |
|---|---|
| `GameEngine.cs` | Command/query dispatch, simulation advancement, commit, and construction of the aggregate `GameView`. |
| `GameEngine.Network.cs` | Scan/discovery, connect/home, analyze, root access and network queries. |
| `GameEngine.Operations.cs` | Start/cancel hacking operations and resolve operation completion effects. |
| `GameEngine.Activities.cs` | Study, crime, company work and faction work activity lifecycle and progression. |
| `GameEngine.Player.cs`, `Files.cs`, `Programs.cs`, `Hardware.cs`, `Augmentations.cs`, `Skills.cs`, `Companies.cs`, `Factions.cs`, `Chronicle.cs`, `EventRules.cs` | Feature-specific command/query handlers and supporting view construction. |
| `GameEngine.Persistence.cs` | Handles the snapshot query by capturing the current state. |

The dispatch tables in `GameEngine.cs` route typed command/query contracts to these handlers. A new partial file therefore extends the central engine implementation; it does not create a new runtime boundary.

## 2. Gameplay state components

The `GameState` aggregate is the ownership point for mutable gameplay state. Feature state objects encapsulate the data and local operations for their area, while the engine coordinates cross-feature rules and transitions.

```mermaid
flowchart TB
    Engine["GameEngine"]
    State["GameState"]
    Network["NetworkState"]
    Player["PlayerState"]
    Files["FileSystemState"]
    Operations["OperationsState"]
    Activities["ActivityState"]
    Organizations["CompanyState and FactionState"]
    Progression["Skills, Programs, Hardware and Augmentations"]
    Chronicle["ChronicleState"]
    Config["GameSetup / BalanceConfig / GameContent"]
    Random["DeterministicRandom"]

    Engine --> State
    State --> Network
    State --> Player
    State --> Files
    State --> Operations
    State --> Activities
    State --> Organizations
    State --> Progression
    State --> Chronicle
    State --> Config
    State --> Random
```

This diagram groups related feature state for readability; it does not mean the grouped classes share a single state object. The concrete state types are properties on `GameState`.

| Feature area | State component(s) | Typical responsibilities |
|---|---|---|
| Network | `NetworkState`, `ServerState` | Server topology and per-server state, ports, root access, backdoors and server resources. |
| Player | `PlayerState` | Current/home server, working directory, money, discovered servers and experience. |
| Files | `FileSystemState` | In-game files and directories, addressed through virtual paths. |
| Operations | `OperationsState`, `OperationState` | Active timed operations, ownership/actor and completion tracking. |
| Activities | `ActivityState` | Current study, crime, company-work or faction-work activity. |
| Organizations | `CompanyState`, `FactionState` | Employment/rank/reputation and faction membership/work state. |
| Progression | `ProgramState`, `HardwareState`, `AugmentationState` | Owned programs/hardware/augmentations and related progression state. |
| Chronicle | `ChronicleState` | Unlocks, narrative entries, discoveries and dialogue queue/state. |
| Shared support | `BalanceConfig`, `GameContent`, `DeterministicRandom` | Balance/content inputs and deterministic random state used by gameplay. |

The current model does not introduce a separate top-level economy state aggregate. Money is held by player/server state and changed through the owning gameplay handlers.

## 3. Contracts, views and events

Core contracts are the public boundary used by consumers. Commands represent requested state changes and include an `Actor`; queries request data; views expose immutable read models; events describe committed gameplay occurrences.

```mermaid
flowchart LR
    Caller["Caller"]
    Command["ICommand<TResult> + Actor"]
    Query["IQuery<TResult>"]
    Game["IGame"]
    Engine["GameEngine"]
    State["GameState"]
    Result["CommandResult<TResult> / query result"]
    View["GameView"]
    Event["GameEvent"]

    Caller -->|SendAsync| Command
    Caller -->|QueryAsync| Query
    Command --> Game
    Query --> Game
    Game --> Engine
    Engine --> State
    Engine --> Result
    Engine --> View
    Engine --> Event
    Result --> Caller
    View -.->|Current / Views| Caller
    Event -.->|Events| Caller
```

- `IGame` is the primary interaction contract: current view, observable views/events, clock, command submission and query execution.
- `ICommand<TResult>` and `IQuery<TResult>` are typed requests. The actor is supplied with a command, not embedded as mutable caller state.
- `CommandResult<TResult>` represents accepted or rejected command outcomes; query handlers return their typed read result.
- `GameView` is an aggregate of feature-specific immutable view records in `NullByte.Core.Views`.
- `GameEvent` records domain occurrences. Events are collected during engine work and sequenced at commit before publication.

## 4. Presentation components

Presentation owns the WPF application and translates user-facing interactions into Core contracts. It consumes immutable views and events to update the interface.

```mermaid
flowchart TB
    App["App composition root"]
    Shell["ShellWindow / MainWindowViewModel"]
    Presenters["Feature ViewModels and presenters"]
    Terminal["CommandTerminal"]
    Parser["TerminalCommandParser"]
    Dispatcher["TerminalCommandDispatcher"]
    Catalog["TerminalCommandCatalog / descriptors"]
    Commands["Terminal command handlers"]
    Session["IGameSession / IGame"]
    DispatcherUi["UI dispatcher"]

    App --> Shell
    App --> Terminal
    Shell --> Presenters
    Presenters -->|observe views/events| Session
    Presenters --> DispatcherUi
    Shell -->|terminal input| Terminal
    Terminal --> Parser
    Parser --> Dispatcher
    Dispatcher --> Catalog
    Catalog --> Commands
    Commands -->|typed commands and queries| Session
```

- `App` composes the services and attaches the game to the shell after startup.
- `MainWindowViewModel` attaches status, operations, activity, terminal and debug view models to the game/session.
- Feature view models/presenters subscribe to `IGame` views/events and marshal UI updates through the dispatcher abstraction.
- `CommandTerminal` is deliberately WPF-free. It parses and dispatches terminal input through a catalog of command descriptors, formats results, and combines game-event notifications with script-run notifications.
- Terminal command handlers are presentation adapters: they parse user-oriented arguments and call typed Core commands/queries. They are not gameplay rule owners.

## 5. Event-rule components

Event rules are split between declarative rule definitions/effects and a service that reacts to the published event stream.

```mermaid
flowchart LR
    Runtime["GameRuntime event stream"]
    Service["EventRuleService"]
    Rules["EventRules / EventRule"]
    Command["ApplyRuleCommand"]
    Engine["GameEngine"]
    Executor["RuleExecutor"]
    State["GameState"]
    NewEvents["Events emitted by rule effects"]

    Runtime -.->|GameEvent| Service
    Service --> Rules
    Service -->|send as Actor.System| Command
    Command --> Engine
    Engine --> Executor
    Executor --> State
    Executor --> NewEvents
    NewEvents --> Runtime
```

`EventRuleService` subscribes to `IGame.Events`, matches each event against the configured rules, and submits an `ApplyRuleCommand` as `Actor.System`. The engine delegates validation/application to `RuleExecutor`, which updates Core state and emits follow-up events. This is asynchronous feedback through the game command boundary, not a direct state mutation from the service. Precise scheduling/order is covered in M5 and relevant gameplay flows in M8.

## 6. Scripting components

Scripting has three distinct responsibilities: host lifecycle, compilation/loading, and adapting the public script contract to the game.

| Component | Responsibility |
|---|---|
| `ScriptHost` | Starts a script run away from the caller/UI synchronization context; compiles, creates an actor and API adapter, executes the assembly, and handles cancellation/failure cleanup. |
| `ScriptCompiler` | Parses and transforms source, invokes Roslyn compilation, and returns diagnostics or compiled assembly bytes. |
| `ScriptAssemblyLoader` | Loads the assembly in a collectible load context, invokes the generated entry point, awaits it, then unloads the context. |
| `ScriptApiAdapter` | Implements `IScriptApi` by translating script-facing requests to `IGame` queries/commands with the script actor. |
| `OperationWaiter` | Bridges a started timed game operation to its eventual completion/cancellation outcome for script calls. |
| `NullByte.ScriptApi` | Defines the stable script-facing API and immutable script result/profile types. |

Compilation internals are documented in M6; execution and operation waiting in M7.

## 7. Persistence components

Persistence is split by responsibility:

- Core defines `GameSnapshot`, validates it against setup/content, and captures/restores gameplay state through `GameState`.
- The engine exposes snapshot capture as a typed query.
- Presentation owns save-directory/file I/O and creates a replacement `GameRuntime` from a loaded snapshot.
- `GameSession.Replace` switches the active game and disposes the previous runtime.

The full save/load sequence, including failure paths and observer behavior, is M10.

## 8. Source references

- [GameState](../../NullByte.Core/Runtime/GameState.cs)
- [GameEngine dispatch, simulation and view creation](../../NullByte.Core/Runtime/GameEngine.cs)
- [GameRuntime](../../NullByte.Core/Runtime/GameRuntime.cs)
- [GameSession](../../NullByte.Core/Runtime/GameSession.cs)
- [GamePublication](../../NullByte.Core/Runtime/GamePublication.cs)
- [Core contracts](../../NullByte.Core/Contracts/IGame.cs)
- [Command result](../../NullByte.Core/Contracts/CommandResult.cs)
- [Feature state and rules](../../NullByte.Core/Gameplay)
- [Feature views](../../NullByte.Core/Views)
- [Application composition](../../NullByte.Presentation/App.xaml.cs)
- [Main window view model](../../NullByte.Presentation/ViewModels/MainWindowViewModel.cs)
- [Command terminal](../../NullByte.Presentation/Terminal/CommandTerminal.cs)
- [Terminal dispatcher](../../NullByte.Presentation/Terminal/TerminalCommandDispatcher.cs)
- [Event rule service](../../NullByte.Core/Gameplay/EventRules/EventRuleService.cs)
- [Rule executor](../../NullByte.Core/Gameplay/EventRules/RuleExecutor.cs)
- [Script host](../../NullByte.Scripting/ScriptHost.cs)
- [Script API adapter](../../NullByte.Scripting/Adapters/ScriptApiAdapter.cs)
- [Script API contract](../../NullByte.ScriptApi/IScriptApi.cs)
- [Snapshot model](../../NullByte.Core/Persistence/GameSnapshot.cs)

## 9. Review notes and limits

- The diagrams are responsibility maps, not exhaustive class diagrams.
- `GameEngine.*.cs` files are partial declarations of one class. They should not be read as separately registered services.
- Feature state classes are aggregated by `GameState`; cross-feature transitions are coordinated by `GameEngine`.
- Event-rule reaction is deliberately shown as an event subscription followed by a queued system command. Its exact timing relative to loop batches and publication is a later flow-level concern.
- Presentation has additional services and view models not drawn individually. They can be added in later component-specific or gameplay-flow diagrams where they materially affect the path.
