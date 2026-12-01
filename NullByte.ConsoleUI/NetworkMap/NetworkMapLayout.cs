using NullByte.Core.Graph;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

public sealed record NetworkMapNode(
    ServerId Id, string Hostname, NetworkServerType Type, bool IsHome, bool IsCurrent,
    int Layer, int X, int Y, int Width, int Track);

/// <summary>Adapts the shared graph layout to the console network map's character-cell geometry.</summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections)
{
    private const int HorizontalGap = 6;
    private const int VerticalGap = 3;
    private const int MarginX = NetworkMapConstants.Margin;
    private const int MarginY = 1;

    public static NetworkMapLayout Create(DiscoveredNetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var servers = snapshot.Servers
            .GroupBy(server => server.Id)
            .Select(group => group.First())
            .ToDictionary(server => server.Id);
        if (!servers.ContainsKey(snapshot.HomeServerId))
            throw new ArgumentException("The discovered network must contain the home server.", nameof(snapshot));

        var labels = servers.Values.ToDictionary(server => server.Id, server =>
            NetworkMapLabel.Format(server.Hostname, server.Type,
                server.Id == snapshot.HomeServerId, server.Id == snapshot.CurrentServerId));
        var widths = labels.ToDictionary(pair => pair.Key, pair => pair.Value.Length + 4);
        var graph = NetworkGraphLayout.Create(
            servers.Values.Select(server => new NetworkGraphNode(
                server.Id.ToString(), server.Hostname)).ToArray(),
            snapshot.Connections.Select(connection => new NetworkGraphConnection(
                connection.FirstServerId.ToString(), connection.SecondServerId.ToString())).ToArray(),
            snapshot.HomeServerId.ToString());

        var positions = graph.Nodes.ToDictionary(position => ServerId.Parse(position.NodeId));
        var maxLayer = graph.Nodes.Max(position => position.Layer);
        var columnWidths = new int[maxLayer + 1];
        foreach (var position in graph.Nodes)
        {
            var id = ServerId.Parse(position.NodeId);
            columnWidths[position.Layer] = Math.Max(columnWidths[position.Layer], widths[id]);
        }

        var columnX = new int[maxLayer + 1];
        for (var layer = 1; layer <= maxLayer; layer++)
            columnX[layer] = columnX[layer - 1] + columnWidths[layer - 1] + HorizontalGap;

        var nodes = servers.Values.Select(server =>
        {
            var position = positions[server.Id];
            var width = widths[server.Id];
            var x = MarginX + columnX[position.Layer] + (columnWidths[position.Layer] - width) / 2;
            var y = MarginY + position.Track * (NetworkMapConstants.BoxHeight + VerticalGap);
            return new NetworkMapNode(server.Id, server.Hostname, server.Type,
                server.Id == snapshot.HomeServerId, server.Id == snapshot.CurrentServerId,
                position.Layer, x, y, width, position.Track);
        }).OrderBy(node => node.Layer).ThenBy(node => node.Track)
          .ThenBy(node => node.Hostname, StringComparer.Ordinal).ToArray();

        var connections = graph.Connections.Select(connection =>
            new DiscoveredNetworkConnection(
                ServerId.Parse(connection.FirstNodeId), ServerId.Parse(connection.SecondNodeId))).ToArray();

        return new NetworkMapLayout(nodes, connections);
    }
}
