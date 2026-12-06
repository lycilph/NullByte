using System.Collections.Concurrent;
using System.Threading.Channels;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Delivers events on a dedicated asynchronous worker, never on the game-state owner.
/// Subscribers receive only events published after their subscription was registered.
/// </summary>
internal sealed class GameEventStream : IObservable<GameEvent>
{
    private readonly ConcurrentDictionary<long, IObserver<GameEvent>> observers = new();
    private readonly Channel<Delivery> events = Channel.CreateUnbounded<Delivery>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true,
            AllowSynchronousContinuations = false
        });

    private readonly object lifecycleLock = new();
    private long nextObserverId;
    private bool isCompleted;

    public IDisposable Subscribe(IObserver<GameEvent> observer)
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

    public bool Publish(GameEvent gameEvent)
    {
        var recipients = observers.ToArray();
        return events.Writer.TryWrite(new Delivery(gameEvent, recipients));
    }

    public void Complete()
    {
        lock (lifecycleLock)
        {
            if (isCompleted)
                return;

            isCompleted = true;
            events.Writer.TryComplete();
        }
    }

    private static void NotifyCompleted(IObserver<GameEvent> observer)
    {
        try
        {
            observer.OnCompleted();
        }
        catch
        {
            // Observer callbacks cannot affect an already completed stream.
        }
    }

    public async Task RunAsync()
    {
        await foreach (var delivery in events.Reader.ReadAllAsync())
        {
            foreach (var (id, observer) in delivery.Observers)
            {
                if (!observers.TryGetValue(id, out var current) || !ReferenceEquals(current, observer))
                    continue;

                try
                {
                    observer.OnNext(delivery.Event);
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
                        // An observer must not terminate event delivery for other subscribers.
                    }
                }
            }
        }

        foreach (var observer in observers.Values)
        {
            try
            {
                observer.OnCompleted();
            }
            catch
            {
                // Observer callbacks are isolated from the event worker.
            }
        }

        observers.Clear();
    }

    private sealed record Delivery(
        GameEvent Event,
        KeyValuePair<long, IObserver<GameEvent>>[] Observers);

    private sealed class Subscription : IDisposable
    {
        private Action? dispose;

        public Subscription(Action dispose)
        {
            this.dispose = dispose;
        }

        public void Dispose() => Interlocked.Exchange(ref dispose, null)?.Invoke();
    }
}
