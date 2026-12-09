namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// A command or query accepted by the game mailbox. Results are completed only after
/// the publication boundary that includes the work item has been published.
/// </summary>
internal abstract class QueuedWorkItem
{
    public abstract void CompleteAfterPublication();

    public abstract void SetException(Exception exception);

    public abstract void SetShutdown();
}
