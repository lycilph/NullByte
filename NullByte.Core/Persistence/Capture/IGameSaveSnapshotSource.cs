namespace NullByte.Core.Persistence.Capture;

/// <summary>
/// Captures authoritative durable game state at a game-owner publication boundary.
/// Implementations must not expose or mutate live domain objects.
/// </summary>
public interface IGameSaveSnapshotSource
{
    Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(
        string contentId,
        string contentVersion,
        CancellationToken cancellationToken = default);
}
