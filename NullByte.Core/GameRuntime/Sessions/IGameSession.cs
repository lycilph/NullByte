namespace NullByte.Core.GameRuntime.Sessions;

/// <summary>
/// Owns the active game runtime and coordinates replacement of game sessions.
/// </summary>
public interface IGameSession : IAsyncDisposable
{
    IGame Current { get; }

    IGameQueries Queries { get; }

    event Action<IGame>? Changed;

    ValueTask ReplaceAsync(IGame replacement);
}
