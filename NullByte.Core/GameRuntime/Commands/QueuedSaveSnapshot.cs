using NullByte.Core.Persistence.Capture;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// A request to capture durable game state at the next publication boundary.
/// The actual projection runs on the game-owner thread, not on the requesting thread.
/// </summary>
internal sealed class QueuedSaveSnapshot(
    string contentId,
    string contentVersion,
    CancellationToken cancellationToken) : QueuedWorkItem
{
    private GameSaveSnapshot? snapshot;
    private Exception? failure;
    private bool wasCanceled;

    public Exception? Failure => failure;

    public TaskCompletionSource<GameSaveSnapshot> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Capture(Func<GameSaveSnapshot> capture)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            wasCanceled = true;
            Completion.TrySetCanceled(cancellationToken);
            return;
        }

        try
        {
            snapshot = capture();
        }
        catch (Exception exception)
        {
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

        if (snapshot is null)
            throw new InvalidOperationException("The save snapshot was not captured.");

        Completion.TrySetResult(snapshot with
        {
            ContentId = contentId,
            ContentVersion = contentVersion
        });
    }

    public override void SetException(Exception exception) =>
        Completion.TrySetException(exception);

    public override void SetShutdown() =>
        Completion.TrySetException(new ObjectDisposedException(
            "Game",
            "The game ended before the save snapshot could be captured."));
}
