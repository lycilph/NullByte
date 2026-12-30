

using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class QueuedDispatcher : IDispatcher
{
    private readonly Queue<Action> pending = new();

    public int PendingCount => pending.Count;

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        pending.Enqueue(action);
    }

    public void RunNext()
    {
        if (pending.Count == 0)
            throw new InvalidOperationException("No dispatcher work is pending.");
        pending.Dequeue()();
    }

    public void RunAll()
    {
        while (pending.Count > 0)
            RunNext();
    }
}
