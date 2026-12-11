using System.Collections.Immutable;
using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetServerDetailsQuery(Guid ServerId) : IGameQuery<ServerDetailsView?>;

internal sealed class GetServerDetailsQueryHandler : IGameQueryHandler<GetServerDetailsQuery, ServerDetailsView?>
{
    public ServerDetailsView? Handle(GetServerDetailsQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(new ServerId(query.ServerId)) ||
            !state.Network.Contains(new ServerId(query.ServerId)))
        {
            return null;
        }

        var server = state.Network.GetServer(new ServerId(query.ServerId));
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
