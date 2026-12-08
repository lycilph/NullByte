using System.Collections.Immutable;

namespace NullByte.Core.Persistence.Capture;

/// <summary>
/// Projects a published runtime view and clock checkpoint into the durable save model.
/// </summary>
public static class GameSaveSnapshotFactory
{
    public static GameSaveSnapshot Create(
        DateTimeOffset createdAt,
        GameView view,
        GameClockRestoreState clockState)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(clockState);

        var servers = view.Servers
            .Select(server => new GameSaveServerSnapshot(
                Guid.Parse(server.Id),
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.MinimumSecurity,
                server.Security,
                server.RamGb,
                server.HasRootAccess))
            .ToImmutableArray();

        var connections = view.Servers
            .SelectMany(server => server.ConnectedServerIds
                .Where(connectedId => StringComparer.Ordinal.Compare(server.Id, connectedId) < 0)
                .Select(connectedId => new GameSaveConnectionSnapshot(
                    Guid.Parse(server.Id),
                    Guid.Parse(connectedId))))
            .ToImmutableArray();

        return new GameSaveSnapshot(
            createdAt,
            view.PlayerMoney,
            clockState.SimulationTime,
            clockState.AccumulatedTime,
            clockState.SimulationTick,
            clockState.SpeedMultiplier,
            servers,
            connections,
            string.Empty,
            string.Empty)
        {
            HomeServerId = view.HomeServerId is null ? null : Guid.Parse(view.HomeServerId),
            CurrentServerId = view.CurrentServerId is null ? null : Guid.Parse(view.CurrentServerId),
            DiscoveredServerIds = view.DiscoveredServerIds.Select(Guid.Parse).ToImmutableArray()
        };
    }
}
