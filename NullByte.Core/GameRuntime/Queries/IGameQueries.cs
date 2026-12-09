namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Provides serialized, typed read access to one game runtime.</summary>
public interface IGameQueries
{
    Task<TResult> QueryAsync<TResult>(
        IGameQuery<TResult> query,
        CancellationToken cancellationToken = default);
}
