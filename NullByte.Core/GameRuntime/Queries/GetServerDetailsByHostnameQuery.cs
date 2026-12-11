using System.Collections.Immutable;
using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Returns details for a discovered server identified by hostname, or null.</summary>
public sealed record GetServerDetailsByHostnameQuery(string Hostname) : IGameQuery<ServerDetailsView?>;

internal sealed class GetServerDetailsByHostnameQueryHandler
    : IGameQueryHandler<GetServerDetailsByHostnameQuery, ServerDetailsView?>
{
    public ServerDetailsView? Handle(GetServerDetailsByHostnameQuery query, GameState state)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(state);
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = state.Network.FindByHostname(query.Hostname);
        if (server is null || !state.Player.HasDiscoveredServer(server.Id))
            return null;

        var discovered = state.Player.DiscoveredServerIds.ToHashSet();
        return new ServerDetailsView(
            server.Id.Value,
            server.Hostname,
            server.Money,
            server.MaximumMoney,
            server.Security,
            server.MinimumSecurity,
            server.RamGb,
            server.HasRootAccess,
            server.BaseDifficulty,
            server.RequiredHackingLevel,
            server.GrowthParameter,
            server.HasBackdoor,
            state.Network.GetConnectedServers(server.Id)
                .Where(connected => discovered.Contains(connected.Id))
                .Select(connected => connected.Id.Value)
                .Order()
                .ToImmutableArray(),
            server.SupportedPorts.Select(port => port.ToString()).Order().ToImmutableArray(),
            server.OpenedPorts.Select(port => port.ToString()).Order().ToImmutableArray(),
            server.RequiredPorts);
    }
}
