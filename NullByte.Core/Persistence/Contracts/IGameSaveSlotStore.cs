namespace NullByte.Core.Persistence.Contracts;

/// <summary>
/// Manages named game-save slots. The reserved autosave slot is managed by the
/// application and cannot be deleted through this contract.
/// </summary>
public interface IGameSaveSlotStore
{
    Task SaveAsync(
        string slotName,
        GameSaveSnapshot snapshot,
        CancellationToken cancellationToken = default);

    Task<GameSaveSnapshot> LoadAsync(
        string slotName,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string slotName,
        CancellationToken cancellationToken = default);
}
