# M7 — Script execution

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone follows a successfully compiled script through assembly loading, invocation, calls through the public Script API, timed-operation coordination, cancellation and terminal reporting. Source resolution and Roslyn compilation are covered in [M6 — Script compilation](script-compilation.md).

## 1. Runtime path at a glance

```mermaid
flowchart TD
    Start["ScriptRunner.RunInBackgroundAsync"]
    Host["ScriptHost.RunAsync"]
    Pool["Task.Run / thread-pool execution"]
    Compile["ScriptCompiler.Compile"]
    HasAssembly{"Assembly emitted?"}
    CompileFail["ScriptRunResult: CompilationFailed"]
    Actor["Actor.Script(scriptId)"]
    Adapter["ScriptApiAdapter : IScriptApi"]
    Loader["ScriptAssemblyLoader.RunAsync"]
    Context["Collectible ScriptLoadContext"]
    Reflect["Find NullByteScript.Run(IScriptApi)"]
    Invoke["Invoke entry point and await returned Task"]
    Result{"Execution outcome"}
    Success["ScriptRunResult: Succeeded"]
    Canceled["CancelOwnedOperationsCommand\nScriptRunResult: Canceled"]
    Failed["CancelOwnedOperationsCommand\nScriptRunResult: Failed"]
    Unload["ScriptLoadContext.Unload()"]
    Notify["ScriptRunner publishes diagnostics/status/output"]
    End([Background run completes])

    Start --> Host --> Pool --> Compile --> HasAssembly
    HasAssembly -->|no| CompileFail --> Notify
    HasAssembly -->|yes| Actor --> Adapter --> Loader --> Context --> Reflect --> Invoke --> Result
    Result -->|normal return| Success --> Unload
    Result -->|token cancellation| Canceled --> Unload
    Result -->|API or other exception| Failed --> Unload
    Unload --> Notify
    Notify --> End
```

The diagram separates three execution domains:

- **Presentation:** `ScriptRunner` tracks runs and turns output/results into terminal notifications.
- **Script worker:** `ScriptHost`, the generated script method and its adapter run off the caller's synchronization context.
- **Game runtime:** Core receives typed commands and queries through `IGame`; mutable gameplay state remains on the game-loop owner thread described in M5.

The script worker does not call Core handlers directly and does not own gameplay state.

## 2. Assembly loading and entry-point invocation

After compilation returns an assembly byte array, `ScriptHost.RunCoreAsync` creates the script identity with `Actor.Script(scriptId)` and constructs a `ScriptApiAdapter` bound to:

- The shared `IGame` session.
- The script-specific actor.
- The output callback supplied by `ScriptRunner`.
- The linked cancellation token for this run.
- The host's shared Core `OperationWaiter`.

It then passes the byte array and adapter to `ScriptAssemblyLoader.RunAsync`.

`ScriptAssemblyLoader`:

1. Creates a uniquely named collectible `AssemblyLoadContext`.
2. Loads the emitted bytes from a read-only `MemoryStream`.
3. Finds the generated `NullByteScript` type and its public static `Run` method using reflection.
4. Invokes `Run` with the adapter as its `IScriptApi` argument.
5. Requires the invocation result to be a `Task` and awaits it.
6. Calls `Unload()` in a `finally` block for success and failure alike.

The custom load context resolves the shared `NullByte.ScriptApi` assembly to the already loaded host assembly. Other assembly requests fall back to the normal load-context resolution path.

Calling `Unload()` initiates unloading of the collectible context; it is not a synchronous guarantee that the runtime has already reclaimed the loaded assembly. The loader does not persist the generated assembly to disk.

```mermaid
sequenceDiagram
    participant Host as ScriptHost
    participant Loader as ScriptAssemblyLoader
    participant ALC as Collectible ScriptLoadContext
    participant Script as NullByteScript
    participant API as ScriptApiAdapter

    Host->>Loader: RunAsync(assemblyBytes, api)
    Loader->>ALC: Create unique collectible context
    Loader->>ALC: LoadFromStream(bytes)
    Loader->>ALC: GetType("NullByteScript")
    Loader->>ALC: GetMethod("Run", Public + Static)
    Loader->>Script: Run(api)
    Script->>API: Script statements call nb.*
    Script-->>Loader: Task completes or faults
    Loader->>ALC: Unload() in finally
    Loader-->>Host: Complete or propagate exception
```

Missing type/method or a non-`Task` entry point is treated as an execution exception. Compilation should normally guarantee the generated entry point, so these checks protect the host against an invalid or unexpected emitted assembly.

## 3. Script API boundary

The public contract lives in `NullByte.ScriptApi`. It is deliberately narrow and independent of Core and Presentation. Scripts receive it as the `nb` parameter:

| Script API | Behavior |
|---|---|
| `nb.Print(message)` | Sends one output line to the host callback. |
| `await nb.GetPlayerAsync()` | Queries the current player profile and maps it to an immutable Script API profile. |
| `await nb.HackAsync(threads = 1)` | Starts a hack operation and waits for completion/cancellation. |
| `await nb.GrowAsync(threads = 1)` | Starts a grow operation and waits for completion/cancellation. |
| `await nb.WeakenAsync(threads = 1)` | Starts a weaken operation and waits for completion/cancellation. |
| `await nb.BackdoorAsync()` | Starts backdoor installation and waits for completion/cancellation. |

The API returns Script API result/profile records rather than exposing Core's mutable state or view types. `ScriptApiException` carries a stable `Code` alongside its message so scripts can catch a gameplay rejection and inspect its reason.

```mermaid
flowchart LR
    subgraph Script["Generated player script"]
        Code["await nb.GetPlayerAsync()\nawait nb.HackAsync()\nnb.Print(...)"]
    end
    subgraph Scripting["NullByte.Scripting"]
        Adapter["ScriptApiAdapter"]
        Waiter["OperationWaiter"]
    end
    subgraph Core["NullByte.Core"]
        Game["IGame"]
        Runtime["GameRuntime / GameEngine"]
        State["Authoritative GameState"]
    end
    Contract["NullByte.ScriptApi\nIScriptApi + immutable DTOs"]

    Code -.-> Contract
    Code --> Adapter
    Adapter -->|query / typed command| Game
    Adapter --> Waiter
    Waiter -->|subscribe to Events| Game
    Waiter -->|send typed operation command| Game
    Game --> Runtime --> State
```

The contract assembly is shared between the host and the collectible script load context. The adapter is host-side implementation; player code sees only `IScriptApi`.

## 4. Query and immediate output calls

`GetPlayerAsync` uses `IGame.QueryAsync(new GetPlayerProfileQuery(), cancellationToken)`. It maps the returned profile into `ScriptPlayerProfile`, including money, home/current server, current directory, hacking level/experience and a copied discovered-server list.

`Print` checks the run cancellation token before invoking the output callback. It does not enqueue a gameplay command or mutate Core state. The callback supplied by `ScriptRunner` turns the string into a `TerminalEntryKind.Output` notification.

Both methods are called from script execution, not from the game-loop thread. The query itself is serialized by the Core runtime and returns an immutable result to the script worker.

## 5. Timed operations and the shared OperationWaiter

Hack, grow, weaken and backdoor share one generic adapter path, `RunOperationAsync`. The adapter supplies a typed Core command and a mapper from the start result plus completion event to the corresponding immutable Script API result.

Core's `OperationWaiter.WaitAsync` coordinates the command and event stream:

1. Subscribe to `IGame.Events` **before** sending the command.
2. Buffer operation events received before the command returns its operation ID. This closes the race where a fast operation could complete before the ID is known.
3. Send the typed command with the script's actor and cancellation token.
4. If Core rejects the command, return a `Rejected` outcome with the rejection code and message.
5. On success, match buffered and future operation events by the returned operation ID.
6. Await the matching completion or `OperationCanceled` event, then dispose the subscription.

The adapter maps outcomes:

- **Rejected:** throws `ScriptApiException`, preserving the Core rejection code (or `operation-rejected` fallback).
- **Completed:** maps the start result and completion event to the appropriate Script API result.
- **Canceled by a gameplay cancellation event:** throws `ScriptApiException("operation-canceled", ...)`, unless the script's own token is also canceled, in which case cancellation is propagated as `OperationCanceledException`.

```mermaid
sequenceDiagram
    participant Script as Player script
    participant Adapter as ScriptApiAdapter
    participant Waiter as Core OperationWaiter
    participant Game as IGame / GameRuntime
    participant Engine as GameEngine
    participant Events as Game event stream

    Script->>Adapter: await nb.HackAsync(threads)
    Adapter->>Waiter: WaitAsync(Actor.Script(id), HackCommand, token)
    Waiter->>Events: Subscribe first
    Waiter->>Game: SendAsync(HackCommand, Actor.Script(id), token)
    Game->>Engine: Queue command
    Engine-->>Game: Start result with operation ID
    Game-->>Waiter: Operation start result
    Note over Waiter: Match any buffered event by operation ID
    loop Until matching operation event
        Engine-->>Events: HackCompleted or OperationCanceled
        Events-->>Waiter: Event
    end
    Waiter-->>Adapter: Completed / Canceled / Rejected outcome
    Adapter-->>Script: ScriptHackResult or exception
```

The operation is advanced by the ordinary fixed-step simulation. Awaiting it suspends the script's asynchronous method; it does not block the game-loop thread or the terminal command handler. Other scripts and player commands can continue to use the same game runtime while the script waits.

The script actor is the operation owner. Core's `CancelOwnedOperationsCommand` removes only operations owned by the actor supplied with that command and emits an `OperationCanceled` event for each removed operation.

## 6. Cancellation and failure behavior

Cancellation has two related but distinct effects:

- The run's cancellation token stops supported waits and is checked by adapter calls such as `Print` and `GetPlayerAsync`.
- The host then sends `CancelOwnedOperationsCommand` with the script actor and `CancellationToken.None`, ensuring active timed operations owned by the script are removed even though the original run token is canceled.

`ScriptHost.RunCoreAsync` catches three categories after successful compilation:

| Condition | Host result | Cleanup |
|---|---|---|
| Run token cancellation | `Canceled` | Cancel operations owned by the script actor |
| `ScriptApiException` | `Failed`, error includes stable code and message | Cancel owned operations |
| Any other exception | `Failed`, error contains exception message | Cancel owned operations |
| Normal entry-point completion | `Succeeded` | Load context unload requested by loader |

Compilation failure is returned before the actor/adapter/loader path and does not execute the script. Cancellation detected before compilation returns `Canceled` without creating a load context.

Cancellation is cooperative, not a mechanism for forcibly terminating arbitrary C# code. The compiler is synchronous and does not receive a cancellation token. A script executing a long synchronous computation or an infinite loop without reaching a cancellation-aware API call cannot be interrupted by the current implementation. In that case, `CancelAllAsync` must continue waiting for that run to finish; graceful shutdown can consequently remain pending. The same limitation applies to code that blocks a worker thread synchronously.

A cancellation request while a timed operation is active cancels the waiter and then removes the actor-owned operation through Core. The cancellation test verifies that the operation is removed, an `OperationCanceled` event is emitted for the script actor, and advancing simulation afterward does not grant the operation's rewards.

## 7. Terminal lifecycle and notifications

`ScriptRunner.Start` assigns IDs such as `script-1`, creates a linked cancellation source, stores the run in its active set, publishes a start notification, and launches `RunInBackgroundAsync`. It does not await the script, so the terminal's `run` command returns immediately.

During execution:

- Each `nb.Print` call becomes a terminal output notification.
- Compilation diagnostics become terminal error entries containing script ID, diagnostic ID, line, column and message.
- A canceled run produces a system notification.
- A failed run produces an error notification.
- A successful run currently produces no explicit “completed” notification; only its script output and the initial start entry are visible.

In the `finally` block, the runner removes the run from its active set, disposes its linked cancellation source and completes its run-completion task.

`CommandTerminal.Notifications` merges script-runner notifications with formatted Core gameplay event notifications. The terminal view model therefore receives script output through the same asynchronous notification surface used for other gameplay messages.

```mermaid
sequenceDiagram
    participant Command as ScriptCommands
    participant Runner as ScriptRunner
    participant Host as ScriptHost
    participant Terminal as CommandTerminal / terminal view

    Command->>Runner: Start(path, source, token)
    Runner->>Terminal: Started script-id from path
    Runner-->>Command: Return immediately
    Runner->>Host: RunAsync(...) in background
    loop Script is running
        Host-->>Runner: output callback (nb.Print)
        Runner->>Terminal: Output notification
    end
    alt Compilation failed
        Host-->>Runner: CompilationFailed + diagnostics
        Runner->>Terminal: Diagnostic error entries
    else Canceled
        Host-->>Runner: Canceled
        Runner->>Terminal: Script canceled system entry
    else Runtime/API failure
        Host-->>Runner: Failed + error
        Runner->>Terminal: Script failed error entry
    else Success
        Host-->>Runner: Succeeded
        Note over Runner,Terminal: No explicit success-completed entry today
    end
    Runner->>Runner: Remove active run, dispose CTS, complete task
```

## 8. Multiple scripts, save replacement and shutdown

Each call to `Start` creates an independent script ID, cancellation source and active-run record. The runner tracks multiple active runs in a synchronized set. Each script has its own `Actor.Script(scriptId)`, so Core can cancel one script's operations without canceling another script's operations.

The current lifecycle has two important bulk-stop paths:

- **Load a save:** the save command loads the replacement runtime, awaits `ScriptRunner.CancelAllAsync()`, then replaces the session runtime. This prevents scripts from continuing to issue calls against a session whose active runtime is being replaced.
- **Exit:** the `exit` command awaits `CancelAllAsync()` before invoking the application shutdown callback. The callback schedules WPF shutdown on the dispatcher. The normal application-exit cleanup then disposes the terminal, event rules and session.

`CancelAllAsync` snapshots active runs, cancels each token and awaits each run's completion task. `ScriptRunner.Dispose` also cancels current runs and disposes its notification subject, but does not itself await run completion. The explicit awaited paths are therefore significant for save replacement and graceful exit.

## Source references

- [ScriptHost.cs](../../NullByte.Scripting/ScriptHost.cs)
- [ScriptAssemblyLoader.cs](../../NullByte.Scripting/Compilation/ScriptAssemblyLoader.cs)
- [ScriptApiAdapter.cs](../../NullByte.Scripting/Adapters/ScriptApiAdapter.cs)
- [IScriptApi.cs](../../NullByte.ScriptApi/IScriptApi.cs)
- [ScriptApiException.cs](../../NullByte.ScriptApi/ScriptApiException.cs)
- [OperationWaiter.cs](../../NullByte.Core/Gameplay/Operations/OperationWaiter.cs)
- [OperationMessages.cs](../../NullByte.Core/Gameplay/Operations/OperationMessages.cs)
- [GameEngine.Operations.cs](../../NullByte.Core/Runtime/GameEngine.Operations.cs)
- [ScriptRunner.cs](../../NullByte.Presentation/Terminal/ScriptRunner.cs)
- [CommandTerminal.cs](../../NullByte.Presentation/Terminal/CommandTerminal.cs)
- [SystemCommands.cs](../../NullByte.Presentation/Terminal/Commands/SystemCommands.cs)
- [App.xaml.cs](../../NullByte.Presentation/App.xaml.cs)
- [ScriptHostTests.cs](../../NullByte.Scripting.Tests/ScriptHostTests.cs)
- [M5 — Main game loop](game-loop.md)
- [M6 — Script compilation](script-compilation.md)

## Tests and verification points

The current `ScriptHostTests` cover:

- Script output and player-profile query through Core.
- Compilation failure not executing script output and mapping a diagnostic to the original source line (M6 cross-check).
- A rejected hack surfaced as a catchable `ScriptApiException` with the Core rejection code.
- An uncaught Script API exception becoming a failed run result.
- A runtime exception becoming a failed run result.
- Execution off the caller thread and without its synchronization context.
- Hack and grow waiting for their matching completion events and returning mapped results.
- Cancellation removing the script-owned active operation and preventing its later reward.

The Core `OperationWaiterTests` cover the shared subscribe-before-send/event-matching behavior. Core gameplay tests cover owner-scoped cancellation. The terminal's exit and save-replacement paths use the runner's awaited bulk-cancellation operation.

## Review notes

- The script worker and game-loop owner thread are distinct. All gameplay state changes still pass through `IGame` and the Core command/query queue.
- `OperationWaiter` is a Core shared primitive also used by terminal gameplay commands; it is not a script-only service.
- Cancellation is cooperative. Synchronous script code that never calls the API cannot currently be interrupted, and this can delay `CancelAllAsync` and graceful shutdown.
- The collectible load context receives an unload request in `finally`; actual reclamation is governed by .NET collectible-context lifetime rules.
- A successful run has no explicit terminal completion message at present. The document intentionally records this current behavior rather than proposing a UI change.
