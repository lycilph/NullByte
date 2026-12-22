using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Operations;

public abstract record OperationWaitOutcome<TStarted>
    where TStarted : IOperationStart
{
    public sealed record Rejected(string? Code, string? Message) : OperationWaitOutcome<TStarted>;

    public sealed record Completed(TStarted Started, GameEvent Event) : OperationWaitOutcome<TStarted>;

    public sealed record Canceled(TStarted Started, OperationCanceled Event) : OperationWaitOutcome<TStarted>;
}

/// <summary>
/// Starts a timed operation and waits for its matching completion or cancellation event.
/// Subscriptions are established before the command is sent so fast and pre-identifier
/// events cannot be missed. Caller cancellation only cancels the wait; operation
/// cancellation is reported as a <see cref="OperationWaitOutcome{TStarted}.Canceled"/> outcome.
/// </summary>
public sealed class OperationWaiter
{
    private readonly IGame game;

    public OperationWaiter(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public async Task<OperationWaitOutcome<TStarted>> WaitAsync<TStarted>(
        Actor actor,
        ICommand<TStarted> command,
        CancellationToken cancellationToken = default)
        where TStarted : IOperationStart
    {
        ArgumentNullException.ThrowIfNull(command);

        var gate = new object();
        var bufferedEvents = new List<GameEvent>();
        long? operationId = null;
        var resolution = new TaskCompletionSource<GameEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = game.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is not IOperationEvent operationEvent)
                return;

            lock (gate)
            {
                if (operationId is null)
                    bufferedEvents.Add(gameEvent);
                else if (operationEvent.OperationId == operationId.Value)
                    resolution.TrySetResult(gameEvent);
            }
        });

        var startResult = await game.SendAsync(command, actor, cancellationToken).ConfigureAwait(false);
        if (!startResult.IsSuccess)
        {
            return new OperationWaitOutcome<TStarted>.Rejected(
                startResult.RejectionCode,
                startResult.Message);
        }

        var started = startResult.Value!;
        lock (gate)
        {
            operationId = started.OperationId;
            foreach (var gameEvent in bufferedEvents)
            {
                if (gameEvent is IOperationEvent operationEvent &&
                    operationEvent.OperationId == started.OperationId)
                {
                    resolution.TrySetResult(gameEvent);
                    break;
                }
            }

            bufferedEvents.Clear();
        }

        var resolved = await resolution.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return resolved switch
        {
            OperationCanceled canceled => new OperationWaitOutcome<TStarted>.Canceled(started, canceled),
            IOperationEvent operationEvent when operationEvent.OperationId == started.OperationId =>
                new OperationWaitOutcome<TStarted>.Completed(started, resolved),
            _ => throw new InvalidOperationException("Unexpected operation completion event.")
        };
    }
}
