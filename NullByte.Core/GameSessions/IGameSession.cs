namespace NullByte.Core.GameSessions;

/// <summary>
/// Coordinates the lifecycle of the active game session.
/// </summary>
public interface IGameSession
{
    Task StartNewGameAsync(CancellationToken cancellationToken = default);

    Task ResetAsync(CancellationToken cancellationToken = default);

    Task PauseAsync(CancellationToken cancellationToken = default);

    Task ResumeAsync(CancellationToken cancellationToken = default);

    Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default);

    Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
