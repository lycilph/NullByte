using System.Collections.Concurrent;
using System.Threading.Channels;

namespace NullByte.Core.GameRuntime.Streaming;

/// <summary>
/// How a <see cref="BroadcastStream{T}"/> treats values that its observers have not consumed yet.
/// </summary>
internal enum DeliveryMode
{
    /// <summary>Every published value is delivered, in order, through an unbounded queue.</summary>
    Ordered,

    /// <summary>Only the newest undelivered value is kept; older ones are coalesced away.</summary>
    LatestOnly
}

/// <summary>
/// Delivers published values on a dedicated asynchronous worker, never on the publishing thread.
/// Each publication captures the subscribers registered at that moment, so subscribers only
/// receive values published after their subscription was registered. A stream may additionally
/// retain a bounded number of values published before its first subscriber and hand them to that
/// subscriber, so output produced while a consumer is still attaching is not lost.
/// </summary>
internal abstract class BroadcastStream<T> : IObservable<T>
{
    private readonly ConcurrentDictionary<long, IObserver<T>> observers = new();
    private readonly Channel<Delivery> deliveries;
    private readonly Lock lifecycleLock = new();
    private long nextObserverId;
    private readonly List<T> retained = [];
    private readonly int retainedLimit;
    private bool hasHadSubscriber;
    private bool isCompleted;
    private Exception? completionError;

    /// <param name="mode">How undelivered values are treated.</param>
    /// <param name="retainedBeforeFirstSubscriber">
    /// How many values published before the first subscription are kept for it. Values beyond the
    /// limit are dropped, so a stream nobody ever subscribes to cannot grow without bound.
    /// </param>
    protected BroadcastStream(DeliveryMode mode, int retainedBeforeFirstSubscriber = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBeforeFirstSubscriber);
        retainedLimit = retainedBeforeFirstSubscriber;

        deliveries = mode == DeliveryMode.LatestOnly
            ? Channel.CreateBounded<Delivery>(
                new BoundedChannelOptions(1)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = true,
                    SingleWriter = true,
                    AllowSynchronousContinuations = false
                })
            : Channel.CreateUnbounded<Delivery>(
                new UnboundedChannelOptions
                {
                    SingleReader = true,

                    // A retained backlog is flushed from the subscribing thread, under the lock.
                    SingleWriter = retainedBeforeFirstSubscriber == 0,
                    AllowSynchronousContinuations = false
                });
    }

    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        long id = 0;
        var notifyCompleted = false;
        Exception? lateError = null;

        lock (lifecycleLock)
        {
            if (isCompleted)
            {
                notifyCompleted = true;
                lateError = completionError;
            }
            else
            {
                id = Interlocked.Increment(ref nextObserverId);
                observers.TryAdd(id, observer);

                if (!hasHadSubscriber)
                {
                    hasHadSubscriber = true;
                    FlushRetained(id, observer);
                }
            }
        }

        if (notifyCompleted)
        {
            NotifyTerminated(observer, lateError);
            return new Subscription(static () => { });
        }

        return new Subscription(() => observers.TryRemove(id, out _));
    }

    public bool Publish(T value)
    {
        if (retainedLimit == 0)
            return deliveries.Writer.TryWrite(new Delivery(value, observers.ToArray()));

        // Serialized with Subscribe so a value is either retained for the first subscriber or
        // delivered to the subscribers already registered, never both and never neither.
        lock (lifecycleLock)
        {
            if (hasHadSubscriber)
                return deliveries.Writer.TryWrite(new Delivery(value, observers.ToArray()));

            if (isCompleted)
                return false;

            if (retained.Count < retainedLimit)
                retained.Add(value);

            return true;
        }
    }

    private void FlushRetained(long id, IObserver<T> observer)
    {
        KeyValuePair<long, IObserver<T>>[] target = [new(id, observer)];
        foreach (var value in retained)
            deliveries.Writer.TryWrite(new Delivery(value, target));

        retained.Clear();
    }

    /// <summary>
    /// Ends the stream. Values published before this call are still delivered first.
    /// When <paramref name="error"/> is supplied, observers receive it through
    /// <see cref="IObserver{T}.OnError"/> instead of a normal completion, so a faulted
    /// producer cannot be mistaken for an orderly shutdown.
    /// </summary>
    public void Complete(Exception? error = null)
    {
        lock (lifecycleLock)
        {
            if (isCompleted)
                return;

            completionError = error;
            isCompleted = true;
            deliveries.Writer.TryComplete();
        }
    }

    public async Task RunAsync()
    {
        await foreach (var delivery in deliveries.Reader.ReadAllAsync())
        {
            foreach (var (id, observer) in delivery.Observers)
            {
                if (!observers.TryGetValue(id, out var current) || !ReferenceEquals(current, observer))
                    continue;

                try
                {
                    observer.OnNext(delivery.Value);
                }
                catch (Exception exception)
                {
                    observers.TryRemove(id, out _);

                    try
                    {
                        observer.OnError(exception);
                    }
                    catch
                    {
                        // An observer must not terminate delivery for other subscribers.
                    }
                }
            }
        }

        var error = completionError;
        foreach (var observer in observers.Values)
            NotifyTerminated(observer, error);

        observers.Clear();
    }

    private static void NotifyTerminated(IObserver<T> observer, Exception? error)
    {
        try
        {
            if (error is null)
                observer.OnCompleted();
            else
                observer.OnError(error);
        }
        catch
        {
            // Observer callbacks cannot affect stream shutdown.
        }
    }

    private sealed record Delivery(T Value, KeyValuePair<long, IObserver<T>>[] Observers);

    private sealed class Subscription(Action dispose) : IDisposable
    {
        private Action? dispose = dispose;

        public void Dispose() => Interlocked.Exchange(ref dispose, null)?.Invoke();
    }
}
