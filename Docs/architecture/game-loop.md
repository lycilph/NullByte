# M5 — Main game loop

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone traces the live runtime loop from queued work or a due simulation step through state mutation, publication and completion. It is based on `GameRuntime`, `GameEngine` and the runtime tests.

## 1. Runtime loop at a glance

```mermaid
flowchart TD
    Start([Loop iteration])
    Check{Stopping?}
    Wait["WaitForWorkOrNextStep"]
    Work{"Queued work available?"}
    Due["Wait until next fixed step\nor wake signal"]
    Timestamp["Measure real elapsed time"]
    Advance["GameEngine.Advance(elapsed)\nscale + accumulate + fixed steps"]
    Drain["Drain up to MaxBatchSize\nfrom FIFO queue"]
    Execute["Execute each command/query\non owner thread"]
    Commit{"Batch non-empty\nor simulation steps ran?"}
    Publish["Commit GamePublication\nupdate Current + Clock\nemit view and events"]
    Clock["Refresh Clock only"]
    Complete["Complete queued task sources"]
    Stop([Loop exits])

    Start --> Check
    Check -->|yes| Stop
    Check -->|no| Wait
    Wait --> Work
    Work -->|yes| Timestamp
    Work -->|no; simulation active| Due
    Due --> Timestamp
    Work -->|no; paused or speed zero| Due
    Timestamp --> Advance
    Advance --> Drain
    Drain --> Execute
    Execute --> Commit
    Commit -->|yes| Publish
    Commit -->|no| Clock
    Publish --> Complete
    Clock --> Complete
    Complete --> Start
```

The loop is owned by a dedicated background thread named `NullByte Game`. The runtime serializes engine access there; callers enqueue work and receive tasks rather than executing handlers on their own threads.

## 2. Waiting and wake-up

`WaitForWorkOrNextStep` first checks whether the concurrent queue is already non-empty. If so, it does not wait.

Otherwise it asks `GameEngine.TimeUntilNextStep`:

- If there is no simulation step due (the game is paused or speed is zero), the thread waits indefinitely on the wake signal.
- If a step is due, it waits for the calculated timeout, rounded up to whole milliseconds and clamped to the supported integer range.
- Enqueuing work signals the `AutoResetEvent`, waking the owner thread.
- A due timeout wakes the thread so it can measure elapsed time and advance simulation.

This is a wait/wake loop, not a continuously polling loop. The queue check before waiting also allows already-enqueued work to be processed immediately.

## 3. Fixed-step clock and catch-up

Default loop options:

| Option | Default | Purpose |
|---|---:|---|
| `FixedStep` | 50 ms | Simulation quantum |
| `MaxStepsPerIteration` | 8 | Upper bound on simulation steps in one loop iteration |
| `MaxBatchSize` | 64 | Upper bound on queued commands/queries in one batch |

At the start of each iteration, the runtime measures real elapsed time with the configured `TimeProvider`. It calls `GameEngine.Advance` **before** draining and executing queued work. This means elapsed time since the previous iteration is applied using the speed and pause state that existed before the current batch. A command that changes speed or pause state therefore takes effect after that elapsed interval has been accounted for.

The engine scales real elapsed time by the current simulation speed, accumulates it, and advances only whole fixed steps. Each step increments game elapsed time and advances timed operations and the current activity.

Catch-up is bounded in two ways:

1. Accumulated scaled time is capped at `FixedStep × MaxStepsPerIteration`.
2. The engine executes at most `MaxStepsPerIteration` steps in that call.

Any elapsed-time excess beyond that cap is discarded rather than carried forward as an unbounded backlog. A remainder smaller than one fixed step is retained for a later iteration.

```mermaid
flowchart LR
    Real["Real elapsed time"] --> Scale["Multiply by simulation speed"]
    Scale --> Cap["Cap accumulated time\nto FixedStep × MaxSteps"]
    Cap --> Acc["Add to accumulated remainder"]
    Acc --> Due{"At least one full step\nand under step limit?"}
    Due -->|yes| Step["Subtract FixedStep\nadvance game elapsed time\nadvance operations + activity"]
    Step --> Due
    Due -->|no| Remainder["Keep sub-step remainder"]
```

## 4. Queueing, batching and ordering

`SendAsync` and `QueryAsync` create typed work items and enqueue them in a `ConcurrentQueue`. Both signal the wake event. A command work item retains its `Actor`; a query work item retains its query.

At each iteration the runtime drains no more than `MaxBatchSize` items. The queue is FIFO, so items within and across batches preserve enqueue/dequeue order.

Within one iteration the ordering is:

1. Measure elapsed real time.
2. Advance due simulation steps.
3. Drain one bounded batch.
4. Execute each work item sequentially on the owner thread.
5. Commit and publish if the batch was non-empty or at least one simulation step ran.
6. Complete the tasks for the batch.

Consequences:

- Simulation advancement precedes commands and queries drained in that iteration.
- Commands and queries in the same batch observe prior work in that batch; a query queued after a command observes that command's mutation.
- If more work remains than the batch limit, it is handled in a later iteration.
- Queries are serialized with commands; they do not read mutable state concurrently.
- A batch containing only queries still triggers a commit/publication because the batch is non-empty.

## 5. Command handling, rejection and exceptions

Each queued command calls `GameEngine.ExecuteCommand(command, actor)`; each queued query calls `GameEngine.ExecuteQuery(query)`.

The engine dispatches to the typed handler. A command handler may reject a request through a failed `CommandResult`; this is an ordinary result, not an exception. Rejected commands do not apply their requested mutation. If a work item's execution throws, the runtime faults that item's task and continues processing the remaining work items in the drained batch.

The engine accumulates emitted events during command handling and simulation. Event sequence numbers are assigned at commit, in emission order, not at the moment an event is first created.

## 6. Commit and publication boundary

```mermaid
sequenceDiagram
    participant Runtime as GameRuntime (owner thread)
    participant Engine as GameEngine
    participant State as Mutable GameState
    participant View as GameView
    participant Queue as Work items
    participant Observers as Observable subscribers

    Runtime->>Engine: Advance(elapsed)
    Engine->>State: Run due fixed steps
    Runtime->>Engine: ExecuteCommand / ExecuteQuery (batch)
    Engine->>State: Apply accepted mutations / read queries
    Runtime->>Engine: Commit()
    Engine->>Engine: Sequence pending events
    Engine->>View: Create immutable view
    Engine-->>Runtime: GamePublication(view, events)
    Runtime->>Runtime: Volatile.Write(Current, view and Clock)
    Runtime->>Observers: View stream OnNext
    Runtime->>Observers: Event stream OnNext (each event)
    Runtime->>Queue: Complete tasks for batch
```

When a publication is required, `GameEngine.Commit`:

1. Assigns increasing sequence numbers to pending events in emission order.
2. Clears the pending-event list.
3. Builds a fresh immutable `GameView`.
4. Returns both in a `GamePublication`.

The runtime writes the current view and clock, emits the view, then emits each event. The view and event observables are configured with `ObserveOn(scheduler)`; observer callbacks are therefore dispatched through that scheduler rather than invoked as direct engine work on the owner thread.

Only after `Publish` returns does the runtime complete the tasks for the drained batch. The task continuations use `RunContinuationsAsynchronously`, so caller continuations are not run inline by the task completion call.

If no command/query was drained and no simulation step ran, there is no new view/event publication; the runtime only refreshes its exposed clock value.

## 7. Threading and caller contract

| Concern | Thread / behavior |
|---|---|
| Enqueue command/query | Calling thread |
| Queue and wake signal | Thread-safe coordination primitives |
| Wait, elapsed-time measurement and loop | Dedicated game-owner thread |
| Engine command/query handlers | Game-owner thread |
| Fixed-step simulation | Game-owner thread |
| Mutable `GameState` access | Game-owner thread only |
| `Current` / `Clock` reads | Volatile-published values |
| View/event observer callbacks | Configured Rx scheduler |
| Awaiting caller continuation | Asynchronous task continuation |

The public `IGame` contract exposes current immutable state, observables, clock and asynchronous command/query methods. It does not expose the engine or mutable state.

Cancellation is checked before a work item is enqueued. The current `GameRuntime` implementation does not register the token with an already-enqueued work item, so cancellation after enqueue does not remove or interrupt that work item.

## 8. Shutdown

Disposal is idempotent. The runtime marks itself stopping, signals the wake event so a waiting owner thread can wake, joins the loop thread, completes and disposes the view/event subjects, and disposes the wake signal. New enqueue attempts after stopping/disposal throw `ObjectDisposedException`.

This document describes the observed shutdown path; it does not imply cooperative cancellation of currently executing handlers.

## Source references

- [GameRuntime.cs](../../NullByte.Core/Runtime/GameRuntime.cs)
- [GameEngine.cs](../../NullByte.Core/Runtime/GameEngine.cs)
- [GameLoopOptions.cs](../../NullByte.Core/Runtime/GameLoopOptions.cs)
- [GamePublication.cs](../../NullByte.Core/Runtime/GamePublication.cs)
- [IGame.cs](../../NullByte.Core/Contracts/IGame.cs)
- [GameRuntimeTests.cs](../../NullByte.Core.Tests/GameRuntimeTests.cs)
- [GameEngineTests.cs](../../NullByte.Core.Tests/GameEngineTests.cs)

## Review notes

- Confirm the documented catch-up behavior: elapsed time is capped at the configured maximum accumulation, so large pauses do not create an unbounded simulation backlog.
- Confirm that command/query task completion after observer scheduling is described clearly enough; publication calls `OnNext` through the configured observable pipeline before the queued tasks are completed.
- The cancellation note is intentionally narrow: the token is checked before enqueue, not used to cancel queued work.
- Script-specific waits and cancellation propagation are covered in M7, not in this loop-level overview.
