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
/// receive values published after their subscription was registered.
/// </summary>
internal abstract class BroadcastStream<T> : IObservable<T>
{
    private readonly ConcurrentDictionary<long, IObserver<T>> observers = new();
    private readonly Channel<Delivery> deliveries;
    private readonly Lock lifecycleLock = new();
    private long nextObserverId;
    private bool isCompleted;

    protected BroadcastStream(DeliveryMode mode)
    {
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
                    SingleWriter = true,
                    AllowSynchronousContinuations = false
                });
    }

    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        long id = 0;
        var notifyCompleted = false;

        lock (lifecycleLock)
        {
            if (isCompleted)
            {
                notifyCompleted = true;
            }
            else
            {
                id = Interlocked.Increment(ref nextObserverId);
                observers.TryAdd(id, observer);
            }
        }

        if (notifyCompleted)
        {
            NotifyCompleted(observer);
            return new Subscription(static () => { });
        }

        return new Subscription(() => observers.TryRemove(id, out _));
    }

    public bool Publish(T value) =>
        deliveries.Writer.TryWrite(new Delivery(value, observers.ToArray()));

    public void Complete()
    {
        lock (lifecycleLock)
        {
            if (isCompleted)
                return;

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

        foreach (var observer in observers.Values)
            NotifyCompleted(observer);

        observers.Clear();
    }

    private static void NotifyCompleted(IObserver<T> observer)
    {
        try
        {
            observer.OnCompleted();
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
