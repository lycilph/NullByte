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

    private long nextObserverId;
    private int isCompleted;

    public IDisposable Subscribe(IObserver<GameEvent> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        if (Volatile.Read(ref isCompleted) != 0)
            throw new InvalidOperationException("The game event stream has completed.");

        var id = Interlocked.Increment(ref nextObserverId);
        observers.TryAdd(id, observer);

        if (Volatile.Read(ref isCompleted) == 0)
            return new Subscription(() => observers.TryRemove(id, out _));

        observers.TryRemove(id, out _);
        try
        {
            observer.OnCompleted();
        }
        catch
        {
            // A completed stream cannot be affected by a late observer callback.
        }

        return new Subscription(static () => { });
    }

    public bool Publish(GameEvent gameEvent)
    {
        var recipients = observers.ToArray();
        return events.Writer.TryWrite(new Delivery(gameEvent, recipients));
    }

    public void Complete()
    {
        Interlocked.Exchange(ref isCompleted, 1);
        events.Writer.TryComplete();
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
