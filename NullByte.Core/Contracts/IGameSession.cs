namespace NullByte.Core.Contracts;

/// <summary>
/// Minimal active-game wrapper so load can swap runtimes without long-lived consumers
/// holding a stale <see cref="IGame"/>.
/// </summary>
public interface IGameSession : IGame
{
    IGame Active { get; }

    void Replace(IGame game);
}
