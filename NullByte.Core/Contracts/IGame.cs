using NullByte.Core.Views;

namespace NullByte.Core.Contracts;

public interface IGame
{
    GameView Current { get; }

    IObservable<GameView> Views { get; }

    IObservable<GameEvent> Events { get; }

    GameClock Clock { get; }

    Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default);

    Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default);
}
