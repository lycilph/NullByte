using NullByte.Domain.Progression;

namespace NullByte.Core.Persistence.Contracts;

/// <summary>
/// Coordinates capture, storage, restoration and replacement of the active game session.
/// </summary>
public interface IGameSaveCoordinator
{
    Task SaveAsync(string slotName, CancellationToken cancellationToken = default);

    Task AutosaveAsync(CancellationToken cancellationToken = default);

    Task StartNewGameAsync(ProgressionMode mode, CancellationToken cancellationToken = default);

    /// <summary>Installs queued augmentations and starts a fresh run while retaining permanent progress.</summary>
    Task PrestigeAsync(CancellationToken cancellationToken = default);

    Task LoadAsync(string slotName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default);

    Task DeleteAsync(string slotName, CancellationToken cancellationToken = default);
}
