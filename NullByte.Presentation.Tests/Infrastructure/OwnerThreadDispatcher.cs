using System.Collections.Concurrent;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>
/// Executes immediate posts on the owning "UI" thread and queues posts made by
/// background threads until the test pumps the queue on that owning thread.
/// </summary>
internal sealed class OwnerThreadDispatcher : IDispatcher, IDisposable
{
    private readonly BlockingCollection<Action> pending = [];
    private readonly int ownerThreadId = Environment.CurrentManagedThreadId;

    public int OwnerThreadId => ownerThreadId;

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Environment.CurrentManagedThreadId == ownerThreadId)
            action();
        else
            pending.Add(action);
    }

    public void PumpUntil(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition())
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
                throw new TimeoutException("The owner thread dispatcher did not reach the expected state.");
            if (pending.TryTake(out var action, remaining))
                action();
        }
    }

    public void Dispose() => pending.Dispose();
}
