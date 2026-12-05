namespace NullByte.Core.Content;

/// <summary>
/// Supplies a fully loaded and validated content set in Core-owned runtime definitions.
/// </summary>
public interface IGameRuntimeContentProvider
{
    Task<GameRuntimeContent> LoadAsync(CancellationToken cancellationToken = default);
}
