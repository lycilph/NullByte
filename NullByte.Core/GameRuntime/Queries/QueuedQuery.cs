using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Queries;

internal abstract class QueuedQuery : QueuedWorkItem
{
    public abstract void Execute(GameQueryHandlerRegistry handlers, GameState state);
}

internal sealed class QueuedQuery<TResult>(
    IGameQuery<TResult> query,
    CancellationToken cancellationToken) : QueuedQuery
{
    private TResult? result;
    private Exception? failure;
    private bool hasResult;
    private bool wasCanceled;

    public Exception? Failure { get; private set; }

    public TaskCompletionSource<TResult> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override void Execute(GameQueryHandlerRegistry handlers, GameState state)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            wasCanceled = true;
            Completion.TrySetCanceled(cancellationToken);
            return;
        }

        try
        {
            result = handlers.Handle(query, state);
            hasResult = true;
        }
        catch (Exception exception)
        {
            // A query failure belongs to this request. It must not fault the game-owner
            // loop or prevent later mailbox work from being processed.
            failure = exception;
        }
    }

    public override void CompleteAfterPublication()
    {
        if (wasCanceled)
            return;

        if (failure is not null)
        {
            Completion.TrySetException(failure);
            return;
        }

        if (Failure is not null)
        {
            Completion.TrySetException(Failure);
            return;
        }

        if (!hasResult)
            throw new InvalidOperationException("The query did not produce a result.");

        Completion.TrySetResult(result!);
    }

    public override void SetException(Exception exception) =>
        Completion.TrySetException(exception);

    public override void SetShutdown() =>
        Completion.TrySetException(new ObjectDisposedException(
            "Game",
            "The game ended before the query could be completed."));
}
