using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Reactive.Subjects;

namespace NullByte.Scripting.Tests.Infrastructure;

/// <summary>
/// Test wrapper that can hold matching events until released, so tests can order
/// asynchronous event observation deterministically relative to commands or starts.
/// </summary>
internal sealed class SelectiveEventGame : IGame, IDisposable
{
    private readonly IGame inner;
    private readonly Func<GameEvent, bool> deferPredicate;
    private readonly bool disposeInner;
    private readonly Subject<GameEvent> events = new();
    private readonly List<GameEvent> deferred = [];
    private readonly Lock gate = new();
    private readonly IDisposable subscription;
    private bool disposed;

    public SelectiveEventGame(
        IGame inner,
        Func<GameEvent, bool>? deferEvents = null,
        bool disposeInner = false)
    {
        this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
        deferPredicate = deferEvents ?? (_ => false);
        this.disposeInner = disposeInner;
        subscription = inner.Events.Subscribe(OnInnerEvent);
    }

    public GameView Current => inner.Current;

    public IObservable<GameView> Views => inner.Views;

    public IObservable<GameEvent> Events => events;

    public GameClock Clock => inner.Clock;

    public Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default) =>
        inner.SendAsync(command, actor, cancellationToken);

    public Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default) =>
        inner.QueryAsync(query, cancellationToken);

    public void ReleaseDeferred()
    {
        GameEvent[] pending;
        lock (gate)
        {
            pending = [.. deferred];
            deferred.Clear();
        }

        foreach (var gameEvent in pending)
            Publish(gameEvent);
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }

        subscription.Dispose();
        events.OnCompleted();
        events.Dispose();
        if (disposeInner && inner is IDisposable disposable)
            disposable.Dispose();
    }

    private void OnInnerEvent(GameEvent gameEvent)
    {
        if (!deferPredicate(gameEvent))
        {
            Publish(gameEvent);
            return;
        }

        lock (gate)
        {
            if (!disposed)
                deferred.Add(gameEvent);
        }
    }

    private void Publish(GameEvent gameEvent)
    {
        lock (gate)
        {
            if (disposed)
                return;
            events.OnNext(gameEvent);
        }
    }
}
