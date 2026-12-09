using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>
/// Handles a read-only query on the game-owner thread.
/// Implementations must be synchronous, bounded, side-effect free and must return immutable data.
/// </summary>
public interface IGameQueryHandler<TQuery, TResult>
    where TQuery : IGameQuery<TResult>
{
    TResult Handle(TQuery query, GameState state);
}
