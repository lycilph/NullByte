# NullByte Architecture

**Status:** The rewrite is in progress. Sections marked **implemented** describe code in the tree; sections marked **planned** are agreed targets from `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md`.

## Project layout

| Project | Target | Responsibility | Dependencies |
|---|---|---|---|
| `NullByte.Core` | `net11.0` | Game state, gameplay rules, fixed-step loop, commands, queries, views, events, progression/narrative runtime, content records and save snapshot model. No WPF, I/O or Roslyn. | `System.Reactive` |
| `NullByte.ScriptApi` | `net11.0` | Narrow script-facing contracts and immutable DTOs referenced by compiled player scripts. | None |
| `NullByte.Scripting` | `net11.0` | Roslyn compilation, script host lifecycle and adapter mapping `ScriptApi` calls to Core commands/queries. | `Core`, `ScriptApi`, Roslyn |
| `NullByte.Presentation` | `net11.0-windows` | WPF host, views/view models and adapters for JSON content, saves, settings, external integrations and composition. | `Core`, `Scripting`, WPF/UI packages, Rx |

`NullByte.Domain`, `NullByte.Content`, `NullByte.Infrastructure` and `NullByte.Wpf.Resources` are merged into Core/Presentation. `NullByte.ContentEditor` is dropped for now.

## Core contracts (implemented)

```csharp
public enum ActorKind { Ui, Terminal, Script, System, Integration }
public readonly record struct Actor(ActorKind Kind, string Id = "");

public interface ICommand<TResult> { }
public interface IQuery<TResult> { }

public sealed record CommandResult<TResult>
{
    public bool IsSuccess { get; }
    public TResult? Value { get; }
    public string? RejectionCode { get; }
    public string? Message { get; }
    // Success(value), Rejected(code, message), Failed(message)
}

public abstract record GameEvent
{
    public long Sequence { get; init; }
}

public interface IGame
{
    GameView Current { get; }
    IObservable<GameView> Views { get; }
    IObservable<GameEvent> Events { get; }
    GameClock Clock { get; }

    Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default);

    Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query, CancellationToken cancellationToken = default);
}
```

### Commands and queries

- All state changes enter through typed command records grouped by feature. Dispatch is a feature-grouped switch/handler method in Core; there are no handler registries or one-class-per-command files.
- Commands and queries enter a bounded FIFO mailbox from any caller thread. Queries execute read-only on the loop and return immutable results.
- Cancellation only prevents enqueueing. Once accepted, an item runs to completion in its batch.
- A command/query task completes after its batch has published the new view and emitted its events; it does not wait for Rx observers.
- Ordinary gameplay rejection is `CommandResult.Rejected`, not an exception.

### Current headless slice

Stage 1 provides `EarnMoneyCommand(decimal Amount, string Reason)`, `GetMoneyQuery`, `MoneyEarned` and `PlayerView(decimal Money)` to exercise command, query, view and event publication end to end. These are scaffolding and will be replaced/absorbed as gameplay systems arrive.

## Game loop (implemented)

A dedicated background thread named `NullByte Game` owns all mutation. The synchronous engine advances by explicit elapsed time, and the runtime can be constructed in tests with a fake `TimeProvider` and Rx scheduler so steps run without sleeps.

```text
loop:
  wait until work is queued or the next fixed step is due
  drain up to MaxBatchSize queued items in FIFO order
  execute commands; collect emitted events
  execute queries read-only
  accumulate elapsed real time * speed on the monotonic clock
  run due fixed steps, bounded by MaxStepsPerIteration and max accumulated time
  if the batch did work or any step ran:
      stamp event sequence numbers
      publish immutable GameView
      emit collected events to Rx streams
  complete the batch's callers
```

- Default fixed step: 50 ms; up to 8 catch-up steps per iteration; accumulated time is capped at `FixedStep * MaxStepsPerIteration`. Speed starts at 1, not paused; speed/pause controls arrive with game systems.
- `GameClock` is an immutable snapshot (`Elapsed`, `Speed`, `IsPaused`) updated at publication.
- Timed operations (planned) are explicit data advanced by fixed steps, not `Task.Delay` tasks. Completion and cancellation are handled on the loop.
- Event sequence numbers are assigned at publication; `Views` publishes before `Events` for the same transition.

## Views and queries (partially implemented)

- `GameView` is an immutable record composed of immutable section records. Stage 1 has `PlayerView`; planned sections include skills, operations, activity, progression and narrative.
- `Current` returns the latest published `GameView` from any thread.
- `Views` and `Events` deliver off the loop through an Rx scheduler. Slow consumers may lag or coalesce; there is no replay-for-first-subscriber or custom broadcast machinery.
- Stable/larger data (network overview, server details, listings, file contents, botnet state, save snapshots) will be read through typed queries sharing the mailbox.
- A save request (planned) is a query returning an immutable snapshot DTO; serialization and file I/O happen in Presentation adapters off-loop. Loading builds and validates a replacement runtime before swapping it into the session.

## Commands, events, narrative and progression

There is one immutable past-tense event vocabulary (for example `MoneyEarned`, and planned gameplay events such as `HackCompleted`, `ServerConnected`, `FileCreated`, `RuleApplied`, `NarrativeEntryAdded`, `AugmentationInstalled`, `PrestigeCompleted`).

A narrative/progression service (planned) subscribes to `Events` off-thread, matches event-only triggers and submits typed commands back via `IGame.SendAsync` with `Actor.System`. Consequences apply on a later loop iteration. See `GAMEPLAY.md` and `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` for the rule and state model.

## Persistence boundary (planned)

One versioned JSON save model covers permanent and run state (player, network, filesystem, botnet, activities, progression, narrative log/dialogue, random state, clock). There is no migration/restoration pipeline or deep validation layer initially. Presentation adapters own JSON I/O, named slots and autosave.
