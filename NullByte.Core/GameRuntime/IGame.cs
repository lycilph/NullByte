namespace NullByte.Core.GameRuntime;

/// <summary>
/// The application boundary for submitting state changes and observing published state.
/// </summary>
public interface IGame : IAsyncDisposable
{
    Task<CommandResult<TResult>> SubmitAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default);

    GameView Current { get; }

    IObservable<GameView> Views { get; }

    IObservable<GameEvent> Events { get; }

    GameClock Clock { get; }
}
