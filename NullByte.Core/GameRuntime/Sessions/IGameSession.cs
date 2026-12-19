using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.Core.GameRuntime.Sessions;

/// <summary>
/// Owns the active game runtime and coordinates replacement of game sessions.
/// </summary>
public interface IGameSession : IAsyncDisposable
{
    IGame Current { get; }

    IGameQueries Queries { get; }

    /// <summary>
    /// The published game view of whichever game is active. Subscribers stay attached when the game is
    /// replaced: the stream moves to the replacement game and emits its current view first.
    /// </summary>
    IObservable<GameDynamicView> Views { get; }

    /// <summary>
    /// The events of whichever game is active. Subscribers stay attached when the game is replaced.
    /// </summary>
    IObservable<GameEvent> Events { get; }

    /// <summary>
    /// Raised after a replacement has committed. Prefer <see cref="Views"/> and <see cref="Events"/> for
    /// streaming data; use this only to reset state that belongs to a specific game.
    /// </summary>
    event Action<IGame>? Changed;

    ValueTask ReplaceAsync(IGame replacement);
}
