namespace NullByte.Core.Persistence;

/// <summary>
/// Captures a save snapshot from the latest published game state and its clock.
/// Implementations must not expose or mutate live domain objects.
/// </summary>
public interface IGameSaveSnapshotSource
{
    GameSaveSnapshot CaptureSaveSnapshot(string contentId, string contentVersion);
}
