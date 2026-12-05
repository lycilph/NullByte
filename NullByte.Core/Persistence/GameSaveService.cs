using NullByte.Core.GameSessions;

namespace NullByte.Core.Persistence;

/// <summary>
/// Coordinates save and load use cases between the active game session and a save store.
/// </summary>
public sealed class GameSaveService
{
    private readonly IGameSession gameSession;
    private readonly IGameSaveStore saveStore;

    public GameSaveService(IGameSession gameSession, IGameSaveStore saveStore)
    {
        ArgumentNullException.ThrowIfNull(gameSession);
        ArgumentNullException.ThrowIfNull(saveStore);

        this.gameSession = gameSession;
        this.saveStore = saveStore;
    }

    /// <summary>
    /// Captures the active session on its game thread and persists the resulting snapshot.
    /// </summary>
    public async Task<GameSaveSnapshot> SaveAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await gameSession.CaptureSaveSnapshotAsync(cancellationToken);
        await saveStore.SaveAsync(snapshot, cancellationToken);
        return snapshot;
    }

    /// <summary>
    /// Loads and validates a complete snapshot before asking the session to replace its state.
    /// A read or deserialization failure therefore leaves the active session untouched.
    /// </summary>
    public async Task<GameSaveSnapshot> LoadAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await saveStore.LoadAsync(cancellationToken);
        await gameSession.RestoreSaveSnapshotAsync(snapshot, cancellationToken);
        return snapshot;
    }
}
