using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace NullByte.Core.Runtime;

/// <summary>
/// Forwards views, events, commands and queries to the active game and switches them
/// to a replacement runtime. The replaced runtime is disposed after the switch.
/// </summary>
public sealed class GameSession : IGameSession, IDisposable
{
    private readonly BehaviorSubject<IGame> active;
    private readonly IObservable<GameView> views;
    private readonly IObservable<GameEvent> events;
    private readonly Lock gate = new();
    private int disposed;

    public GameSession(IGame initial)
    {
        ArgumentNullException.ThrowIfNull(initial);

        active = new BehaviorSubject<IGame>(initial);
        views = active.Select(game => game.Views.StartWith(game.Current)).Switch();
        events = active.Select(game => game.Events).Switch();
    }

    public IGame Active => active.Value;

    public GameView Current => active.Value.Current;

    public IObservable<GameView> Views => views;

    public IObservable<GameEvent> Events => events;

    public GameClock Clock => active.Value.Clock;

    public Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default) =>
        active.Value.SendAsync(command, actor, cancellationToken);

    public Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default) =>
        active.Value.QueryAsync(query, cancellationToken);

    public void Replace(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        IGame previous;
        lock (gate)
        {
            previous = active.Value;
            if (ReferenceEquals(previous, game))
                return;

            active.OnNext(game);
        }

        if (previous is IDisposable disposable)
            disposable.Dispose();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        IGame game;
        lock (gate)
        {
            game = active.Value;
            active.OnCompleted();
            active.Dispose();
        }

        if (game is IDisposable disposable)
            disposable.Dispose();
    }
}
