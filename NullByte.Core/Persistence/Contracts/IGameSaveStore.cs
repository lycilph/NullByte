namespace NullByte.Core.Persistence.Contracts;

/// <summary>
/// Reads and writes immutable game save snapshots.
/// Implementations own the persistence mechanism; Core owns the contract.
/// </summary>
public interface IGameSaveStore
{
    Task SaveAsync(GameSaveSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<GameSaveSnapshot> LoadAsync(CancellationToken cancellationToken = default);
}
