using System.Collections.Concurrent;

namespace NullByte.Core.Threading;

/// <summary>
/// Queues continuations for execution on one designated game thread.
/// </summary>
public sealed class GameSynchronizationContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> queue = new();
    private readonly object completionLock = new();
    private int gameThreadId;
    private volatile bool isCompleted;

    public bool IsBound => Volatile.Read(ref gameThreadId) != 0;
    public bool IsGameThread => Volatile.Read(ref gameThreadId) == Environment.CurrentManagedThreadId;
    public bool IsCompleted => isCompleted;
    public int PendingCount => queue.Count;

    public void BindToCurrentThread()
    {
        if (isCompleted)
        {
            throw new InvalidOperationException("A completed synchronization context cannot be bound.");
        }

        if (Interlocked.CompareExchange(ref gameThreadId, Environment.CurrentManagedThreadId, 0) != 0)
        {
            throw new InvalidOperationException("The synchronization context is already bound to a thread.");
        }

        SetSynchronizationContext(this);
    }

    public void Release()
    {
        VerifyAccess();
        SetSynchronizationContext(null);
        Volatile.Write(ref gameThreadId, 0);
    }

    public override void Post(SendOrPostCallback callback, object? state)
    {
        ArgumentNullException.ThrowIfNull(callback);

        lock (completionLock)
        {
            if (isCompleted)
            {
                throw new InvalidOperationException("The synchronization context has completed and no longer accepts work.");
            }

            queue.Enqueue((callback, state));
        }
    }

    public override void Send(SendOrPostCallback callback, object? state)
        => throw new NotSupportedException("Synchronous cross-thread dispatch is not supported. Use the game-thread invocation API.");

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>
    /// Drains only callbacks that were queued when this batch began.
    /// Newly posted callbacks are deferred until the next batch.
    /// </summary>
    public int DrainBatch()
    {
        VerifyAccess();

        var batchSize = queue.Count;
        var processed = 0;
        List<Exception>? exceptions = null;

        while (processed < batchSize && queue.TryDequeue(out var item))
        {
            processed++;

            try
            {
                item.Callback(item.State);
            }
            catch (Exception exception)
            {
                (exceptions ??= []).Add(exception);
            }
        }

        if (exceptions is not null)
        {
            throw new AggregateException("One or more callbacks posted to the game thread failed.", exceptions);
        }

        return processed;
    }

    public void Complete()
    {
        lock (completionLock)
        {
            isCompleted = true;
            queue.Clear();
        }
    }

    public void VerifyAccess()
    {
        if (!IsGameThread)
        {
            throw new InvalidOperationException("This operation must be performed on the game thread.");
        }
    }
}
