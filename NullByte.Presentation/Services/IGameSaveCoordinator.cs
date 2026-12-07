using NullByte.Core.Persistence;

namespace NullByte.Services;

/// <summary>
/// Application-level orchestration for named game saves and restoration.
/// </summary>
public interface IGameSaveCoordinator
{
    Task SaveAsync(string slotName, CancellationToken cancellationToken = default);

    Task AutosaveAsync(CancellationToken cancellationToken = default);

    Task LoadAsync(string slotName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default);

    Task DeleteAsync(string slotName, CancellationToken cancellationToken = default);
}
