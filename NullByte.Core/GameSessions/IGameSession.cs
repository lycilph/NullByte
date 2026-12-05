namespace NullByte.Core.GameSessions;

/// <summary>
/// Coordinates the lifecycle of the active game session.
/// </summary>
public interface IGameSession : IAsyncDisposable
{
    Task StartNewGameAsync(CancellationToken cancellationToken = default);

    Task ResetAsync(CancellationToken cancellationToken = default);

    Task PauseAsync(CancellationToken cancellationToken = default);

    Task ResumeAsync(CancellationToken cancellationToken = default);

    Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default);

    Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);

    Task<NullByte.Core.Persistence.GameSaveSnapshot> CaptureSaveSnapshotAsync(CancellationToken cancellationToken = default);

    Task RestoreSaveSnapshotAsync(NullByte.Core.Persistence.GameSaveSnapshot snapshot, CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
