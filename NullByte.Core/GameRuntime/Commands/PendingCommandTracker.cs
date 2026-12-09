namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Tracks commands that are waiting on a timed operation, and those whose operation has resolved
/// but whose result has not been published yet. Owned by the game-owner thread.
/// </summary>
internal sealed class PendingCommandTracker
{
    private readonly List<QueuedCommand> waiting = [];
    private readonly List<QueuedCommand> resolved = [];

    public bool HasResolved => resolved.Count > 0;

    public void Track(QueuedCommand command)
    {
        if (command.IsPending)
            waiting.Add(command);
    }

    /// <summary>Moves commands whose operation has finished from waiting to resolved.</summary>
    public void CollectResolved() =>
        waiting.RemoveAll(command =>
        {
            if (!command.ResolvePending())
                return false;

            resolved.Add(command);
            return true;
        });

    /// <summary>Completes the resolved commands; call only after their state was published.</summary>
    public void CompleteResolved()
    {
        foreach (var command in resolved)
            command.CompleteAfterPublication();

        resolved.Clear();
    }

    public void Fail(Exception exception)
    {
        foreach (var command in resolved)
            command.SetException(exception);
        foreach (var command in waiting)
            command.SetException(exception);

        Clear();
    }

    public void RejectAsShutdown()
    {
        foreach (var command in resolved)
            command.SetShutdown();
        foreach (var command in waiting)
            command.SetShutdown();

        Clear();
    }

    private void Clear()
    {
        resolved.Clear();
        waiting.Clear();
    }
}
