using System.Collections.Concurrent;
using System.Threading.Channels;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Delivers events on a dedicated asynchronous worker, never on the game-state owner.
/// </summary>
internal sealed class GameEventStream : IObservable<GameEvent>
{
    private readonly ConcurrentDictionary<long, IObserver<GameEvent>> observers = new();
    private readonly Channel<GameEvent> events = Channel.CreateUnbounded<GameEvent>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true,
            AllowSynchronousContinuations = false
        });

    private long nextObserverId;

    public IDisposable Subscribe(IObserver<GameEvent> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        var id = Interlocked.Increment(ref nextObserverId);
        observers.TryAdd(id, observer);
        return new Subscription(() => observers.TryRemove(id, out _));
    }

    public bool Publish(GameEvent gameEvent) => events.Writer.TryWrite(gameEvent);

    public void Complete() => events.Writer.TryComplete();

    public async Task RunAsync()
    {
        await foreach (var gameEvent in events.Reader.ReadAllAsync())
        {
            foreach (var (id, observer) in observers)
            {
                try
                {
                    observer.OnNext(gameEvent);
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
