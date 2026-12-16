namespace NullByte.Core.Integrations;

/// <summary>
/// Controls the external integration endpoint independently of the game-session lifecycle.
/// Implementations must make start and stop idempotent.
/// </summary>
public interface IExternalIntegrationHost : IAsyncDisposable
{
    IntegrationHostStatus Status { get; }

    event EventHandler? StatusChanged;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task RestartAsync(CancellationToken cancellationToken = default);
}
