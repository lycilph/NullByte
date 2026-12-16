using NullByte.Domain;
using NullByte.Domain.Facts;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Networking;

/// <summary>Applies the immediate-neighbour discovery rule for a network scan.</summary>
public sealed class ScanCommandHandler : ICommandHandler<ScanCommand, ScanResult>
{
    public CommandResult<ScanResult> Handle(
        ScanCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<ScanResult>.Rejected(
                "player-not-connected",
                "The player is not connected to a server.");

        var currentServer = state.Network.GetServer(currentServerId);
        var neighbors = state.Network.GetConnectedServers(currentServerId)
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var newlyDiscovered = new List<DiscoveredServer>();

        foreach (var neighbor in neighbors)
        {
            if (state.Player.DiscoverServer(neighbor.Id))
                newlyDiscovered.Add(new DiscoveredServer(neighbor.Id.Value, neighbor.Hostname));
        }

        if (newlyDiscovered.Count > 0)
            context.PublishFact(new ServersDiscoveredFact(newlyDiscovered.ToImmutableArray()));

        return CommandResult<ScanResult>.Success(new ScanResult(
            currentServer.Hostname,
            neighbors.Select(server => server.Hostname).ToArray()));
    }
}
