# NullByte Architecture

## Purpose and status

NullByte is being rebuilt as a WPF game. The previous console implementation on `Version0_8` is a behavioural reference, not a runtime dependency.

This document records the architecture's invariants, contracts and boundaries: project responsibilities and dependencies, the Domain model and ownership rules, the game application contract (owner-thread pipeline, immutable views, queries), the fixed-step game loop, timed operations, the facts/progression/narrative boundary, persistence, the terminal command framework, and consumer boundaries. It does not recount milestone history or feature implementation: milestone status, scope and acceptance criteria are in [ROADMAP.md](ROADMAP.md), and the source map is in [CODEBASE.md](CODEBASE.md), and dated rationale is in [DECISIONS.md](DECISIONS.md).

Known limitation: transactional rollback for partially mutating failed commands, simulation steps or fact processing is not provided.

## WPF editor and virtual file access

The editor is a Presentation feature and accesses the virtual filesystem only through typed Core commands. Documents retain their originating server identity, while Core performs path resolution, session validation and conflict-safe writes on the game-owner thread. Presentation owns document tabs, editing state, diagnostics and navigation. The current source map is in [CODEBASE.md](CODEBASE.md); the detailed editor design is retained as a historical record in [EDITOR_SPECIFICATION.md](EDITOR_SPECIFICATION.md).

## Shared script language services

C# language intelligence is implemented independently of editor presentation. `NullByte.Core.Scripting` owns the neutral `IScriptLanguageService` contract and request/result DTOs. Requests contain the unsaved primary buffer, caret offset, document identity/version, completion trigger and a snapshot of included source files. Results cover completion edits, Quick Info, signature help, source definitions and structured compiler/analyzer diagnostics; all are editor-neutral and correlated to the submitted source snapshot. No Roslyn, WPF, AvalonEdit or transport types cross this boundary.

`NullByte.Scripting` implements the contract with Roslyn Workspaces/Features. Quick Info uses Roslyn's QuickInfo service and XML documentation; signature help resolves method/constructor overloads and active parameters; definition lookup maps generated wrapper locations back to the player's script and preserves included-file paths; diagnostics combine Roslyn compiler errors/warnings, script safety analysis, RAM-analysis failures and include-resolution errors with mapped source ranges. `ScriptCompilationEnvironment` owns the shared parse options, compilation options and metadata references used by both the compiler and language service. `ScriptSourceGenerator` builds the same player-script wrapper for compilation and completion while retaining offset mappings back to the original editor buffer. The service builds a Roslyn workspace project from the request and supplied include snapshot; it never reads the VFS or executes player code. `ScriptSourceSnapshotProvider` captures the recursive include graph through typed Core queries, using other open buffers from the same origin server in preference to disk contents. The editor view model captures the root buffer, document identity/version and open-buffer set before awaiting the provider. Requests are cancellable, and document/version/caret/session correlation lets the editor reject stale results.

`NullByte.Presentation` composes the Roslyn service as a singleton and warms it asynchronously after the shell is shown. The AvalonEdit adapter is a separate Presentation concern and consumes only the neutral contract. A future external editor host can use the same contract with its own transport and UI adapter; it must supply equivalent unsaved source and include snapshots rather than adding editor or transport dependencies to Core or Scripting.

## Authored content manifest

Infrastructure's `ContentManifestProvider` reads and caches `Content/manifest.json`. It supplies the authored content identity through `IGameContentIdentityProvider` and resolves any named file entry to a path within the manifest directory. Network, activity-catalogue and balance providers use this shared resolver; each remains responsible for deserializing and validating its own content. The manifest is the only source of content filenames, and paths that are rooted or escape the content directory are rejected. The WPF composition root registers one singleton so identity and all content providers use the same manifest snapshot.

## Project responsibilities and dependencies

| Project | Responsibility |
|---|---|
| `NullByte.Presentation` | WPF executable, presentation, views, view models and composition root |
| `NullByte.Core` | Game application API, command processing, game-loop orchestration, immutable read models and application use cases |
| `NullByte.Domain` | Live game state, entities, gameplay rules and deterministic domain operations |
| `NullByte.Content` | Authored definitions, content schema and validation |
| `NullByte.ScriptApi` | Narrow, stable contracts and DTOs exposed to player scripts |
| `NullByte.Scripting` | Roslyn compilation, collectible script loading, execution lifecycle and Core adapter |
| `NullByte.Infrastructure` | Persistence, filesystem access, content loading and external integrations |

The intended dependency direction across all projects is shown in one graph:

```mermaid
flowchart TD
    Presentation --> Core
    Presentation --> Scripting
    Presentation --> Infrastructure
    Scripting --> Core
    Scripting --> ScriptApi
    Infrastructure --> Core
    Infrastructure --> Content
    Core --> Domain
```

An arrow points from the depending project to the project it references. Projects with no outgoing dependencies in this graph (Domain, Content and ScriptApi) remain independent of the other application projects.

- `NullByte.Presentation` depends on application-facing Core contracts. It must not access or mutate Domain entities.
- Core owns orchestration and defines ports for external capabilities. Core may depend on Domain, but not on WPF, Content or Infrastructure.
- Domain owns live game state and rules. It must not depend on Core, WPF, Content, persistence technology or Infrastructure.
- Content is an authored definition model, not live runtime state. It remains independent of Domain and Core.
- Infrastructure implements Core-owned ports and may use Content definitions. It must not become a dependency of Core or Domain.
- `NullByte.Scripting` references Core for the `IGame` application boundary and ScriptApi for the public script contract. It must not reference Domain, Infrastructure or Presentation. Compiled player scripts reference ScriptApi only; they do not receive Core services or mutable state.
- `NullByte.ScriptApi` remains independent of all implementation projects. It contains only script-facing contracts and immutable DTOs.

Architecture tests enforce these dependency directions.

## Domain model and ownership

`NullByte.Domain` currently contains `GameState`, `Player`, `Networking.Network`, `Networking.Server`, `ServerId` and the initial synchronous simulation contract/coordinator.

`GameState` is the aggregate root for a session. It owns a Player, Network and virtual file system. Player owns the player's non-negative decimal money balance and exposes `AddMoney` and `TrySubtractMoney`. Network owns server identity, hostname lookup/uniqueness and undirected connections. A server's immutable ID is distinct from its mutable hostname. Connections are symmetric and reject self-links and duplicates.

`GameState` also owns a purely virtual `VirtualFileSystem`. It stores case-sensitive files and directories by immutable `ServerId`, retains empty directories, validates normalized paths (256 characters and eight levels maximum), preserves file timestamps, and raises change notifications synchronously on the mutating thread. `WorkingDirectory` resolves player paths against the current directory; switching servers starts at root, and deleting or moving the current directory subtree resets it to root. The filesystem has no terminal, scripting, narrative, or host-filesystem dependency.

The Domain model is intentionally small. Extend it with gameplay concepts when a concrete command or simulation mechanic needs them; do not pre-build a generic action framework or duplicate authored content types in Domain.

**One dedicated Core game thread will be the sole owner of mutable live GameState.** Only that thread may mutate Domain state or invoke stateful domain operations. UI, terminal, scripts and background services communicate through Core APIs and immutable snapshots. No external consumer receives a reference to mutable Domain state. This ownership model removes the need for locks around game-state access; it does not mean every service in the application must run on the game thread.

Domain remains synchronous and independent of threading. `IGameSimulation.Advance` receives the fixed duration and returns typed `IGameFact` occurrences produced by that step. Domain receives deterministic inputs such as random values where required; it does not read the wall clock, perform I/O, await tasks or know about the game loop.

## Game application contract

Core exposes a single game-facing application boundary:

```csharp
public enum ActorKind
{
    Terminal,
    Ui,
    Script,
    System,
    Integration
}

public readonly record struct Actor
{
    public Actor(ActorKind kind, string id)
    {
        // Validate the kind and the identity convention for that actor kind.
        Kind = kind;
        Id = id;
    }

    public ActorKind Kind { get; }
    public string Id { get; }
}

public interface IGame : IAsyncDisposable
{
    Task<CommandResult<T>> SubmitAsync<T>(
        ICommand<T> command,
        Actor actor,
        CancellationToken cancellationToken);

    GameDynamicView Current { get; }
    IObservable<GameDynamicView> Views { get; }
    IObservable<GameEvent> Events { get; }
    GameClock Clock { get; }

    // IGameSession exposes the matching IGameQueries service for the active runtime.
}
```

External clients use `ActorKind.Integration` with a stable client/session ID. Integration is distinct from UI and Script: it is not granted UI permissions implicitly. Production policy explicitly limits integration-originated commands to the editor file boundary, with the normal capability checks still applied. A script launched by an integration request executes as a Script actor; the integration identity remains the initiator rather than replacing the script's execution identity.

The contract has these guarantees:

- `SubmitAsync` is the state-changing entry point. Commands and `IGameQueries.QueryAsync` requests are accepted into the same bounded FIFO mailbox and processed by the game owner; callers never invoke handlers directly.
- `Current` is the latest immutable, atomically published `GameDynamicView`. Reading it is safe from any thread and does not enter the mailbox. It contains only frequently changing player statistics, skill values, discovered-server count, active operation progress, botnet lifetime earnings, active activity progress and run-local faction reputation (which accrues continuously during faction work).
- `Views` publishes immutable dynamic snapshots on a dedicated asynchronous worker. It is a latest-state notification stream backed by a bounded capacity-one channel with drop-oldest behavior: if an observer is slower than publication, intermediate snapshots may be coalesced rather than building an unbounded queue. Each publication captures its subscriber set; a subscriber added later does not receive an already-published snapshot. It does not replay; a consumer reads `Current` for its initial state and then subscribes. Observer callbacks never execute on the game owner thread and cannot delay simulation or command processing.
- `Events` exposes immutable facts and lifecycle/delivery notifications in a single ordered stream. Delivery is asynchronous and does not execute observer callbacks on the game thread. Each publication captures its subscriber set, so late subscribers receive no earlier events. Its queue is unbounded to preserve every event without back-pressuring the game owner; a slow observer can delay other observers on that worker, so event volume and callback duration must be monitored.
- Both streams use the BCL `IObservable<T>`/`IObserver<T>` contracts but retain explicit channel-based delivery semantics. Do not replace them with synchronous subjects or add Reactive Extensions to Core merely to gain operators. Rx scheduling/operators do not by themselves preserve the distinct queue bounds, event ordering, subscriber-capture timing and exception-isolation guarantees. `NullByte.Presentation` intentionally references `System.Reactive` and uses it to compose consumer-side update streams and schedule view-model notifications; this is also a project learning objective. Core remains Rx-free.
- The first event subscriber receives the events published before it attached (up to 1,024; later ones are dropped so an unobserved stream cannot grow without bound), so a consumer that subscribes right after a game is created or restored does not miss its first ticks. Every later subscriber receives no replay: it reads `Current` for the initial state and then observes subsequent events. A faulted runtime ends both streams with `OnError` (the same exception `SubmitAsync` throws) rather than `OnCompleted`, so a crash is distinguishable from an orderly shutdown.
- A successful command task and a successful query task complete only after the resulting dynamic snapshot and that batch's events have been published. A caller can therefore read `Current` immediately after receiving a result and see the state covered by that publication.
- Event publication means that events have entered the ordered delivery stream; it does not mean that every subscriber has finished processing them. The game loop never waits for observer code.
- `IGame` is asynchronously disposable. Shutdown stops accepting new work, drains commands and queries already accepted by the mailbox, stops the owner thread and drains/completes event delivery. A command's cancellation token applies while waiting for mailbox acceptance; after acceptance the runtime owns execution and the caller receives its eventual result. A query canceled before handler execution is skipped; a query canceled after it starts continues to completion while its caller may stop waiting. Outstanding query tasks are faulted with `ObjectDisposedException` on orderly shutdown. A command still waiting on a timed operation (or otherwise unfinished) when the game is disposed or replaced completes with a rejected result whose code is `game-shutdown`; only a faulted runtime fails those callers with an exception. `SubmitAsync` on an already-disposed game still throws `ObjectDisposedException`.


`IGameSession` is the application-level owner of the active `IGame` and exposes the matching `IGameQueries` service. The game and query service are replaced together as one runtime instance. The WPF composition root creates one `GameSession` around the initial runtime. Long-lived consumers depend on `IGameSession`, resolve `Current` when issuing work, and must not retain a singleton `IGame` or `GameClock` reference across a load. For streaming data they subscribe once to `IGameSession.Views` and `IGameSession.Events`, which follow the active game across replacement (a replacement re-attaches the subscriber and `Views` emits the new game's current view first). They react to `Changed` only to load or reset state that belongs to one specific runtime. Workspace pages get this through `GamePageViewModelBase`, which also provides the UI-actor command submission and the coalesced refresh used by the Botnet, Cloud Servers, Dark Web, Network Map and activity pages.

A replacement runtime is fully deserialized, migrated, validated and constructed by `IGameFactory` before it is passed to `ReplaceAsync`. The session publishes the replacement to consumers before disposing the previous runtime. Failures before replacement leave the active runtime untouched. Replacing a session interrupts its in-memory timed operations; neither those operations nor running script execution state is serialized in M5.

`GameDynamicView` is a presentation-safe projection containing only frequently changing values. Botnet node count, production, node details and upgrade costs are read through `GetBotnetStateQuery` on activation and after botnet commands. It contains immutable values only: no Domain entities, mutable collections, services, dispatcher references or callbacks. It deliberately excludes network/server collections, filesystem contents and stable player profile data. Publish a new dynamic view atomically after each completed simulation tick and each mailbox-processing boundary; publish the same snapshot to `Views` for asynchronous observation. A batch received while paused or while only a fractional step is accumulated is also published as its own boundary. Consumers may retain old views indefinitely. The factory must not enumerate the network or virtual file system. The concrete `Game` runtime takes ownership of its initial `GameState`; the caller must not retain or use that mutable state after construction.

`GameEvent` is an immutable description of an occurrence, not a mutable notification object. Events are ordered by the state transitions that produced them. The initial event vocabulary should remain small and grow with actual gameplay needs; do not introduce a generic event-bus framework. Initial purpose-specific queries cover player profile, network overview, server details, directory listing, file content and stable botnet configuration. Directory listing and file content remain separate queries.

### Commands and results

A command expresses a requested state change and has a typed result:

```csharp
public interface ICommand<TResult> { }

public interface ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    CommandResult<TResult> Handle(
        TCommand command,
        GameState state,
        CommandContext context);
}
```

Handlers execute synchronously on the dedicated game thread. They must not perform I/O, await, block on other threads, call back into `IGame` or publish directly to external observers. They should validate all expected rejection conditions before mutating state and keep each command's mutation sequence as simple as possible. `CommandContext.PublishEvent` stages immutable events and `CommandContext.PublishFact` stages typed Domain facts; both are retained only when the command succeeds. Facts are transient inputs to the tick's consequence phase, not public events or a persisted history. The Core pipeline completes the request only after snapshot publication and event enqueueing.

The current runtime does not provide transactional rollback for commands, simulation steps or fact processing. A handler, simulation system or facts processor that mutates part of `GameState` and then throws can leave those mutations in the live state, even though its staged facts/events are discarded. For a failed simulation/consequence step, the clock does not consume the fixed duration and no new snapshot/events are published, but the live state may already have been partially mutated. The game-thread ownership model prevents concurrent observation of intermediate mutations, but it does not make a command's mutations atomic. Cancellation requested through `CommandContext` is staged like events and operations: it is applied only if the command is not discarded, so a failed or rejected command cancels nothing. A facts processor that throws does not fault the runtime, because authored progression/narrative content must not be able to end the session: the exception goes to `CommandExceptionObserver`, the events it staged are dropped, and the tick continues (state it already changed is still not rolled back). Exceptions thrown by timed-operation callbacks are reported to the same observer; if only the follow-up (`onCompleted`) fails, the owning command still receives the result of the completion that already changed state. Event objects are also created and assigned sequence numbers when staged, so a command that later fails can leave gaps in the event sequence even though none of its staged events are delivered.

`CommandResult<T>` distinguishes:
- **Success** — the requested state transition was applied and the result is available.
- **Rejected** — an expected gameplay/policy rejection (for example, insufficient money, missing capability or invalid target). This is normal gameplay, not an exception.
- **Failure** — an unexpected execution failure. It is reported distinctly and includes safe diagnostic information; it must not be confused with a gameplay rejection.

Avoid using exceptions for ordinary gameplay outcomes. Domain operations should validate before mutation wherever practical. Until transactional command execution is introduced, handlers and domain operations must take care not to throw after making partial changes. This is a coding discipline rather than a guarantee enforced by Core.

### Actor identity and policy

Actors identify who initiated a command:

| Actor kind | Identity |
|---|---|
| `Terminal` | Interactive terminal; ID is empty |
| `Ui` | WPF interaction; ID is empty |
| `Script` | Script instance ID |
| `System` | Automated game system; stable ID identifies the system when needed |

The actor travels with the submission and is available to the Core command pipeline. A required `IActorPolicy` evaluates actor-specific permissions and costs against authoritative state on the game thread, before the handler runs. Production games composed by `GameFactory` use `CapabilityActorPolicy` around `ScriptRestrictedActorPolicy`: the inner policy retains the script-only deny-list (debug money, Dark Web/augmentation purchases, faction join/work/invitation evaluation, and connected-server terminal/editor file commands), while the outer policy maps typed gameplay commands to authored capability IDs and checks `CapabilityAvailability` for Terminal, WPF and Script actors. System actors remain unrestricted for internal work. Freeplay makes every authored capability available. A mapped command is rejected if its capability definition or availability projection is missing; tests that need to exercise allowed capability-gated commands provide explicit definitions. `AllowAllActorPolicy` remains available for intentionally unrestricted tests and explicit compositions. A policy returns an allow decision or a structured rejection (`code` and `message`). Rejection becomes `CommandResult.Rejected`; the handler is not invoked and cannot mutate state or stage events. Policy implementations must be deterministic and side-effect-free. Core does not isolate policy evaluation from live state, so this requirement is important: a policy that mutates state would bypass the command handler's normal success/failure boundary.

Handlers do not branch on actor kind. The same gameplay command and handler should be usable from Terminal, WPF, scripts and automated systems; the policy pipeline determines whether that actor may perform it and what it costs. Keep actor policy centralized and test it independently.

ScriptApi read-only queries and direct process-launcher operations are authorized at the `ScriptApiAdapter` boundary rather than by adding actor identity to `IGameQueries` or coupling the launcher to Core policy. This keeps general presentation queries and process infrastructure actor-neutral while preventing scripts from bypassing capability requirements through sub-APIs or direct launch/inspect/control calls. Prestige installation is coordinated through the save/session boundary rather than a typed gameplay command, so the Augmentations WPF page checks `prestige.install` before invoking that flow.

### Queries

Typed queries use `IGameQuery<TResult>` and registered `IGameQueryHandler<TQuery,TResult>` implementations. `IGameQueries.QueryAsync` places each query in the same bounded FIFO mailbox as commands. Query handlers execute synchronously and read-only on the game-owner thread, return purpose-specific immutable DTOs and never expose Domain objects. They must be bounded and must not perform I/O, wait, mutate state or call back into the runtime. The implemented query set includes `GetPlayerProfileQuery`, `GetNetworkOverviewQuery`, `GetServerDetailsQuery`, `GetDirectoryListingQuery`, `GetFileContentQuery`, `GetBotnetConfigurationQuery`, `GetBotnetStateQuery` and the capability-filtered `GetJournalGuideQuery`; the latter returns botnet node state and calculated production/upgrade values. Query results complete after the batch's dynamic view and events have been published. Query-only batches are processed while paused or between simulation steps. Cancellation before handler execution skips a queued query; once a handler starts it runs to completion, although the caller may cancel its wait. Unexpected query-handler exceptions fault only their query task and are reported as recoverable failures; runtime-level failures fault all outstanding work deterministically.

## Game loop and tick lifecycle

The game loop coordinates every mutation of live state. The agreed tick order is:

1. **Drain mailbox work:** take a bounded FIFO batch of commands and queries. A bounded batch prevents continuous user input or inspection from starving simulation.
2. **Advance time-dependent work:** advance registered timed operations and simulation systems for the current fixed step.
3. **Evaluate consequences:** evaluate newly produced facts, milestones and narrative consequences. Queue resulting presentation-neutral deliveries.
4. **Publish:** atomically publish one immutable snapshot and enqueue the tick's ordered events for asynchronous delivery; only then complete command and query callers whose work has completed in this boundary.

A tick is a consistency boundary. Consumers see either the previous snapshot or the fully processed new snapshot, never intermediate command or simulation state. Event order reflects already-applied transitions. Events are delivered off-thread, and observer execution is not part of the tick's completion condition.

Commands submitted while a tick is executing—including commands generated by an automated System actor—are queued for a later batch. They are never executed inline or re-entrantly. A system that wants to cause a state change submits a command through the same pipeline.

Mailbox processing is bounded by both a maximum batch size and the loop's scheduling policy. Do not drain until empty: a sustained stream of commands must not prevent fixed-step simulation, timed operations or consequence evaluation from progressing.

### Fixed timestep and game speed

M2 introduces a fixed-step simulation and a game clock. The clock uses a monotonic time source, supports stopped/running/paused states and exposes a speed multiplier. The default multiplier is 1.0; zero freezes game-time advancement, while negative and non-finite values are rejected. A speed change commits elapsed time at the previous rate before applying the new rate. Time spent explicitly paused or while the application is closed is excluded; offline progression is not part of the initial design.

Elapsed real time is accumulated and converted into complete fixed simulation steps. The initial fixed-step duration is configurable and defaults to 50 ms (20 steps per simulated second). The owner loop processes at most four simulation steps per iteration by default; both the step duration and catch-up bound are configurable through GameRuntimeOptions. Fractional remainder and a bounded backlog are retained. At most `GameRuntimeOptions.MaximumAccumulatedTime` (default 5 s) of game time may wait to be simulated; when the loop falls behind that far (a stalled thread, a suspended machine, a speed it cannot sustain) the excess is discarded and reported through `GameClock.DiscardedTime` rather than replayed, and published, step by step. A paused, stopped or zero-speed clock retains backlog without processing it. The simulation advances only when a fixed step has been successfully processed. A failed step does not consume simulation time or publish a partially advanced snapshot. Commands continue to be processed while the clock is paused.

The Domain `IGameSimulation.Advance` boundary returns a collection of typed `IGameFact` values for each successful step. Command handlers can stage the same fact types through `CommandContext.PublishFact`. Core combines command facts with the simulation facts for the current tick and passes an immutable batch to the optional `IFactsProcessor`, which runs synchronously on the owner thread and stages resulting `GameEvent` values through `GameTickContext`. Command events precede consequence events in the published sequence. The processor runs before the snapshot is published, so any state changes it applies are visible in that snapshot. If a command batch has no complete simulation step (for example while paused), its facts are still processed before the command-boundary snapshot; command callers are not blocked waiting for game time. The M8 fact vocabulary now covers completed hacks, network discovery/analysis/connection, root access, backdoor installation, file creation/player-facing reads, script starts, botnet/cloud purchases, supported activity starts and resolved crime attempts. Facts are emitted at the authoritative command or simulation boundary and processed synchronously by the configured `IFactsProcessor`; production composition includes the progression and narrative processors, which run on the game owner thread before publication.

A deterministic/fake time provider is used in tests. Domain receives the fixed duration explicitly and does not depend on Core's clock.

## Timed operations

Long-running gameplay actions such as hack, grow and weaken are world-managed timed operations, not tasks implemented with `Task.Delay`.

A command validates and registers an operation with the game state/runtime. The game loop advances it on subsequent fixed steps. Completion applies the operation's outcome, emits facts/events and resolves the original command submission after the completion tick is published. The returned task therefore represents the gameplay action's completion, not merely successful registration.

Timed operations must be explicit data with stable identity, progress and remaining duration. They must be designed for pause, speed changes, save/restore and deterministic tests. They do not own threads and do not mutate Domain from timer callbacks.

Cancellation is part of the operation lifecycle and is processed by the game owner. Every timed operation records its initiating Actor as its owner. An operation can be canceled individually by operation ID, or collectively when its owner is stopped. Stopping a script cancels all active operations owned by that script; canceling one operation does not stop an otherwise-live script. The script-facing await completes as canceled, allowing the script to catch OperationCanceledException and continue after an individual cancellation. Script-lifetime cancellation remains terminal for that script: the script runtime must not resume it as live work merely because script code catches an operation cancellation. Manual timed actions use the same operation lifecycle; Ctrl+C requests cancellation of the active operation. Cancellation requests are serialized with completion on the game thread, so exactly one terminal transition wins. If cancellation wins, the operation produces no gameplay outcome or completion facts and releases any operation-scoped reservations. If completion wins, its outcome is applied exactly once and later cancellation has no effect. A completed hack attempt may still be unsuccessful; that is distinct from an operation canceled before completion. Cancellation before a command is accepted prevents registration; after acceptance, the operation owner/lifetime cancellation is delivered to the game runtime rather than merely abandoning the caller's wait.

## Scripting boundary

Player scripts are compiled and executed by `NullByte.Scripting` and receive only the public `NullByte.ScriptApi` contract. The adapter translates API calls into typed Core commands and queries against the active game; scripts execute outside the game-owner thread and cannot access Domain or infrastructure services directly.

Scripts run as managed processes with host-server RAM reservations, lifecycle notifications, cooperative cancellation and centrally evaluated actor policy. Compilation performs host-access, blocking-call, cooperative-loop and RAM analysis. The compiler reference allow-list is not a security sandbox, and arbitrary synchronous CPU-bound script code cannot currently be forcibly interrupted.

Running processes are persisted as launch records, including explicitly stored process data, and are started anew after load. Locals, continuations and in-flight operations are not serialized. Current API and process implementation locations are mapped in [CODEBASE.md](CODEBASE.md); historical decisions are recorded in [DECISIONS.md](DECISIONS.md).

## Facts, progression and narrative

Completed gameplay transitions produce typed facts, including completed but unsuccessful attempts. Canceled operations produce no completion facts. Facts describe what happened and carry only the data required by progression and narrative matching. They are buffered during processing and evaluated in the consequence phase of the tick.

Progression and narrative are separate concerns that react to facts:
- Progression evaluates milestone eligibility and durable unlock consequences.
- Discoveries represent independently readable narrative content, including discoveries associated with virtual files.
- Narrative events/messages react to facts and produce presentation-neutral delivery items.
- The presentation acknowledges delivery where required; becoming eligible is not the same as being delivered.

Authored progression and narrative definitions live in Content, with narrative events and discoveries kept in separate `narrative/events.json` and `narrative/discoveries.json` files. Events are authoritative authored content: there are no embedded default events, and a missing referenced file is a content-loading error. Because Core and Domain do not reference Content, Infrastructure loads and validates authored data and adapts it into runtime representations owned by the runtime layers. Content format changes use explicit, ordered migrations. Runtime progression/narrative components evaluate those representations against the current game state. Keep facts as a typed vocabulary, not a generic event bus or an indefinitely retained event log. Persist durable consequences (for example, completed milestone IDs and read discoveries), not transient fact notifications.

The M8 design record is retained historically in [M8_SPECIFICATION.md](M8_SPECIFICATION.md); current milestone status is in [ROADMAP.md](ROADMAP.md).


## Persistence

Infrastructure owns versioned serialization, explicit format migrations and filesystem mechanics. Core owns the save/load use case, immutable save snapshot contract and GameSaveCoordinator; IGameSaveSlotStore is the storage port. Domain does not know about file formats or storage.

A save request enters the shared mailbox and captures authoritative `GameState` plus the matching clock checkpoint on the owner thread at the publication boundary that completes the request. Durable snapshots are not rebuilt on ordinary simulation ticks. `GameSaveSnapshotFactory` is independent of `GameDynamicView` and query DTOs. It must not mix wall-clock elapsed time with simulation time that has not been processed. The current snapshot covers the durable state currently modelled by the runtime: player money, server properties, network connections, game creation time, the position of the game's random sequence (`GameSaveSnapshot.RandomState`) and complete processed/accumulated clock progress, together with content identity/version (read from the content manifest through `IGameContentIdentityProvider`; older content versions are accepted only through registered `IGameSaveMigration` steps). Extend the snapshot when new durable domain state is introduced.

GameSaveCoordinator serializes save/load/list/delete operations. Loading reads and migrates a snapshot, validates content compatibility and saved program/milestone/faction/augmentation/dialogue/narrative references against the active catalogs, reconstructs a new Domain state and clock, creates a replacement runtime, and only then asks IGameSession to replace the active runtime. A failure before replacement leaves the current session untouched. Infrastructure writes each slot through a temporary file before replacing the destination. Manual slots are unlimited; autosave is a reserved slot updated every five minutes while the application is running and once more during orderly application shutdown. Startup restores the autosave before the main window is shown; a missing autosave leaves the newly created game active. If restoration fails, the error is reported, the existing autosave is preserved, and automatic writes are disabled for that run so the invalid save cannot be overwritten. The autosave cannot be deleted through the slot-store contract.

The Settings page is the presentation surface for creating, listing, loading and deleting saves. Loads and deletes require confirmation; the autosave slot is visibly distinguished and protected from deletion. It reports the latest autosave timestamp or failure. Application preferences remain separate from game saves: the application speed preference initializes a new game, while a loaded save restores its own speed without changing that preference. An explicit speed change in Settings updates both the active clock and the application preference.

Active timed operations and running scripts are deliberately not persisted in M5. They are interrupted when the session is replaced or the application closes. Do not serialize tasks, delegates, continuations or script execution state. Running scripts were later given launch-record persistence (DECISIONS ## 48): the Core-owned `IScriptProcessPersistence` port, implemented by `ScriptService`, lets `GameSaveCoordinator` store one record per running process and start those scripts anew, in their original order, after a load has replaced the session. Investigate timed-operation persistence as a separate future feature, including elapsed progress, script/automation interactions and prevention of duplicate completion or rewards.

## Terminal command framework (M6)

The terminal command framework is owned by Core and is separate from the gameplay command pipeline. A terminal command adapts user input to purpose-specific typed queries through `IGameQueries` or to typed `IGame.SubmitAsync` requests; it must not mutate Domain state directly. Query-backed completion is asynchronous and never blocks the WPF input thread. The `Version0_8` implementation is a functional reference only. Retain the new command-object and per-command-completer architecture rather than porting the old monolithic command definition or central completion-kind catalogue.

The target command model has these responsibilities:

- `RoutineDescriptor` carries a canonical command name, description, usage and concise argument metadata. It may also declare aliases and a multi-word command path.
- `IRoutine` executes a command with already-tokenized arguments and a `RoutineContext`.
- `RoutineContext` resolves the currently active `IGame` through `IGameSession`, exposes the terminal actor identity, and provides callbacks for asynchronous output and operation-progress updates.
- `RoutineRegistry` registers routines, resolves canonical names and aliases case-insensitively, supports multi-word paths, rejects duplicate or ambiguous registrations, and exposes deterministic metadata for help and completion. Registration is sealed after composition.
- Argument-specific validation remains with the command unless a repeated concrete use case justifies shared validation infrastructure.
- `CommandLineParser` is the single tokenizer for execution and completion. It handles whitespace, single/double quotes, empty quoted arguments and escapes. Strict execution parsing rejects malformed quotes or trailing escapes without producing executable arguments.
- Completion parsing accepts incomplete quotes/escapes and reports the active argument and caret-relative replacement range. `CompletionService` uses registry metadata for command/alias/path suggestions and delegates argument suggestions to optional `IRoutineCompleter` implementations.
- Completion providers issue narrow typed queries for discovered hostnames, adjacent servers and current-directory entries. They never block the WPF input thread or access mutable Domain entities.

The dispatcher must invoke the shared parser; it must not independently split the input string. Help and command-name completion are derived from registered metadata, not separate hardcoded command lists.

The WPF layer owns input editing, caret management, Tab/Shift+Tab suggestion navigation and suggestion presentation. It delegates completion requests to the Core dispatcher through the terminal session. Opening or cycling a multi-match list only changes the highlighted index; the command input remains untouched until the user applies a selection with Enter or double-click. Escape dismisses the list without changing the input. A single unambiguous suggestion is applied automatically without opening the list. Accepted completions append a trailing whitespace separator when needed, and keyboard navigation keeps the selected suggestion visible. Up/Down browse the terminal view model's application-session command history whenever the completion list is not active; history ignores empty submissions and consecutive duplicates and restores the unfinished input when moving past the newest entry. Core owns command metadata, parsing, resolution and completion semantics. Input changes also dismiss the current suggestion list. The built-in commands (`help`, `clear`, `status`, `scan`, `analyze`, `connect`, `home`, `hack`, `cancel` and `exit`) are registered through the same command framework; `exit` has `quit` and `bye` aliases and delegates shutdown through `IApplicationLifetime`. Gameplay actions continue through `IGame`, and asynchronous operation progress/completion and terminal-owned cancellation retain the runtime lifecycle.

Capability/program/debug-mode availability restrictions, hotkey bindings, file/directory completion and other gameplay-specific completion sources are deferred until their corresponding features are introduced. Command chaining, pipes and a general-purpose shell language are not part of M6.

## Consumer boundaries

- **Terminal:** parses input into typed commands, submits as `Actor.Terminal`, and formats typed results/events. The game publishes focused location and working-directory change events; `TerminalSession` listens directly and updates its prompt. The Core `edit` command returns an editor-open request in `TerminalResult`; Presentation owns navigation and the editor's existing file-open/unsaved-change workflow. The terminal session remains a presentation/input concern; it is not the game command pipeline. It observes `Views` to track operations owned by the terminal actor. While a manual timed operation is active, it blocks new command submission but continues to accept cancellation; script-owned operations do not lock the terminal.
- **WPF:** submits as `Actor.Ui`, binds to immutable snapshots and observes events. View models do not access handlers, Domain state or the mailbox. Presentation view models may use Reactive Extensions to adapt and compose consumer notifications and schedule updates on the WPF dispatcher; their subscriptions are owned and disposed by the application composition root.
- **Scripts:** player C# source is compiled and executed by `NullByte.Scripting`. The script receives only `IScriptApi`; server actions and inspectors are grouped under `nb.Server`, network discovery and connection under `nb.Network`, and process management under `nb.Process`. For example, `nb.Server.HackAsync()` submits the current-server `HackCommand` as `Actor.Script(id)` through `IGame`. `Print` passes output to the run's output callback for the caller to append to the terminal session. Script execution runs outside the game thread. The compiler's reference allow-list is not a security boundary.
- **Automated systems:** use `Actor.System`. Their generated commands are queued for a subsequent batch, never invoked inline during a tick.
