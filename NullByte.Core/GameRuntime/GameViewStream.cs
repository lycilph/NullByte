using System.Collections.Concurrent;
using System.Threading.Channels;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Delivers immutable game snapshots on a dedicated worker, never on the game-state owner.
/// Subscribers receive snapshots published after their subscription was registered.
/// </summary>
internal sealed class GameViewStream : IObservable<GameView>
{
    private readonly ConcurrentDictionary<long, IObserver<GameView>> observers = new();
    private readonly Channel<Delivery> snapshots = Channel.CreateBounded<Delivery>(
        new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
            AllowSynchronousContinuations = false
        });

    private readonly object lifecycleLock = new();
    private long nextObserverId;
    private bool isCompleted;

    public IDisposable Subscribe(IObserver<GameView> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        long id = 0;
        var notifyCompleted = false;

        lock (lifecycleLock)
        {
            if (isCompleted)
                notifyCompleted = true;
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

    public bool Publish(GameView snapshot) =>
        snapshots.Writer.TryWrite(new Delivery(snapshot, observers.ToArray()));

    public void Complete()
    {
        lock (lifecycleLock)
        {
            if (isCompleted)
                return;
            isCompleted = true;
            snapshots.Writer.TryComplete();
        }
    }

    public async Task RunAsync()
    {
        await foreach (var delivery in snapshots.Reader.ReadAllAsync())
        {
            foreach (var (id, observer) in delivery.Observers)
            {
                if (!observers.TryGetValue(id, out var current) || !ReferenceEquals(current, observer))
                    continue;

                try
                {
                    observer.OnNext(delivery.Snapshot);
                }
                catch (Exception exception)
                {
                    observers.TryRemove(id, out _);
                    try { observer.OnError(exception); }
                    catch { /* Observer callbacks cannot terminate snapshot delivery. */ }
                }
            }
        }

        foreach (var observer in observers.Values)
            NotifyCompleted(observer);
        observers.Clear();
    }

    private static void NotifyCompleted(IObserver<GameView> observer)
    {
        try { observer.OnCompleted(); }
        catch { /* Observer callbacks cannot affect stream shutdown. */ }
    }

    private sealed record Delivery(
        GameView Snapshot,
        KeyValuePair<long, IObserver<GameView>>[] Observers);

    private sealed class Subscription(Action dispose) : IDisposable
    {
        private Action? disposeAction = dispose;
        public void Dispose() => Interlocked.Exchange(ref disposeAction, null)?.Invoke();
    }
}