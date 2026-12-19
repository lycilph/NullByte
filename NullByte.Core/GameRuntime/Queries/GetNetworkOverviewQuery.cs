using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetNetworkOverviewQuery : IGameQuery<NetworkOverviewView>;

internal sealed class GetNetworkOverviewQueryHandler : IGameQueryHandler<GetNetworkOverviewQuery, NetworkOverviewView>
{
    public NetworkOverviewView Handle(GetNetworkOverviewQuery query, NullByte.Domain.GameState state)
    {
        var discovered = state.Player.DiscoveredServerIds.ToHashSet();
        var currentServerId = state.Player.CurrentServerId;
        var servers = state.Network.Servers
            .Where(server => discovered.Contains(server.Id))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new NetworkServerSummaryView(
                server.Id.Value,
                server.Hostname,
                state.Network.GetConnectedServers(server.Id)
                    .Where(connected => discovered.Contains(connected.Id))
                    .Select(connected => connected.Id.Value)
                    .Order()
                    .ToImmutableArray(),
                server.Id == state.Player.CurrentServerId,
                server.HasRootAccess,
                server.HasBackdoor,
                server.OpenedPorts.Count,
                server.RequiredPorts,
                // Mirrors the acceptance rules of ConnectCommandHandler for a discovered target.
                currentServerId is { } currentId
                    && server.Id != currentId
                    && (server.HasBackdoor || state.Network.AreConnected(currentId, server.Id))))
            .ToImmutableArray();

        return new NetworkOverviewView(servers.Length, servers);
    }
}
