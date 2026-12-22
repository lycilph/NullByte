using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Operations;

public abstract record HackOperationOutcome
{
    public sealed record Rejected(string? Code, string? Message) : HackOperationOutcome;

    public sealed record Completed(HackResult Started, HackCompleted Event) : HackOperationOutcome;

    public sealed record Canceled(HackResult Started, OperationCanceled Event) : HackOperationOutcome;
}

/// <summary>
/// Starts a timed hack and waits for its matching completion or cancellation event.
/// Subscriptions are established before the command is sent so fast and pre-identifier
/// events cannot be missed. Caller cancellation only cancels the wait; operation
/// cancellation is reported as a <see cref="HackOperationOutcome.Canceled"/> outcome.
/// </summary>
public sealed class HackOperationWaiter
{
    private readonly IGame game;

    public HackOperationWaiter(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public async Task<HackOperationOutcome> WaitAsync(
        Actor actor,
        HackCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var gate = new object();
        var bufferedEvents = new List<GameEvent>();
        long? operationId = null;
        var resolution = new TaskCompletionSource<GameEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = game.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is not (HackCompleted or OperationCanceled))
                return;

            lock (gate)
            {
                if (operationId is null)
                    bufferedEvents.Add(gameEvent);
                else if (IsOperationEvent(gameEvent, operationId.Value))
                    resolution.TrySetResult(gameEvent);
            }
        });

        var startResult = await game.SendAsync(command, actor, cancellationToken).ConfigureAwait(false);
        if (!startResult.IsSuccess)
        {
            return new HackOperationOutcome.Rejected(
                startResult.RejectionCode,
                startResult.Message);
        }

        var started = startResult.Value!;
        lock (gate)
        {
            operationId = started.OperationId;
            foreach (var gameEvent in bufferedEvents)
            {
                if (IsOperationEvent(gameEvent, started.OperationId))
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
            HackCompleted completed => new HackOperationOutcome.Completed(started, completed),
            OperationCanceled canceled => new HackOperationOutcome.Canceled(started, canceled),
            _ => throw new InvalidOperationException("Unexpected operation completion event.")
        };
    }

    private static bool IsOperationEvent(GameEvent gameEvent, long operationId) => gameEvent switch
    {
        HackCompleted hack => hack.OperationId == operationId,
        OperationCanceled canceled => canceled.OperationId == operationId,
        _ => false
    };
}
