using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

public sealed record NetworkMapNode(
    ServerId Id, string Hostname, NetworkServerType Type, bool IsHome, bool IsCurrent,
    int Layer, int X, int Y, int Width);

/// <summary>A compact, deterministic grid layout with home at its centre.</summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height)
{
    private const int ColumnCount = 3;
    private const int ColumnGap = 5;
    private const int RowGap = 4;
    private const int Margin = 4;

    public static NetworkMapLayout Create(DiscoveredNetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var servers = snapshot.Servers.ToDictionary(server => server.Id);
        if (!servers.ContainsKey(snapshot.HomeServerId))
            throw new ArgumentException("The discovered network must contain the home server.", nameof(snapshot));

        var connections = snapshot.Connections
            .Where(edge => servers.ContainsKey(edge.FirstServerId) && servers.ContainsKey(edge.SecondServerId))
            .ToArray();
        var neighbors = servers.Keys.ToDictionary(id => id, _ => new List<ServerId>());
        foreach (var edge in connections)
        {
            neighbors[edge.FirstServerId].Add(edge.SecondServerId);
            neighbors[edge.SecondServerId].Add(edge.FirstServerId);
        }

        var layers = CalculateLayers(snapshot.HomeServerId, neighbors);
        var disconnectedLayer = layers.Values.Max() + 1;
        foreach (var server in snapshot.Servers.Where(server => !layers.ContainsKey(server.Id)))
            layers[server.Id] = disconnectedLayer;

        var placements = new List<(DiscoveredNetworkServer Server, int Row, int Column)>
        {
            (servers[snapshot.HomeServerId], 0, 1)
        };
        var placedColumns = new Dictionary<ServerId, int> { [snapshot.HomeServerId] = 1 };
        var nextRow = 1;

        foreach (var layer in layers.Values.Distinct().Where(value => value > 0).Order())
        {
            var members = snapshot.Servers
                .Where(server => layers[server.Id] == layer && server.Id != snapshot.HomeServerId)
                .OrderBy(server => NeighborColumnAverage(server.Id, neighbors, placedColumns))
                .ThenBy(server => server.Hostname, StringComparer.Ordinal)
                .ToArray();

            for (var index = 0; index < members.Length; index++)
            {
                if (index > 0 && index % ColumnCount == 0)
                    nextRow++;
                var preferredColumn = (int)Math.Round(
                    NeighborColumnAverage(members[index].Id, neighbors, placedColumns));
                var column = members.Length == 1
                    ? Math.Clamp(preferredColumn, 0, ColumnCount - 1)
                    : index % ColumnCount;
                placements.Add((members[index], nextRow, column));
                placedColumns[members[index].Id] = column;
            }
            nextRow++;
        }

        var columnWidths = new int[ColumnCount];
        foreach (var item in placements)
            columnWidths[item.Column] = Math.Max(columnWidths[item.Column], Label(item.Server, snapshot).Length);

        var columnX = new int[ColumnCount];
        for (var column = 1; column < ColumnCount; column++)
            columnX[column] = columnX[column - 1] + columnWidths[column - 1] + ColumnGap;

        var raw = placements.Select(item => new
        {
            item.Server, item.Row, X = columnX[item.Column],
            Width = Label(item.Server, snapshot).Length
        }).ToArray();

        var home = raw.Single(item => item.Server.Id == snapshot.HomeServerId);
        var minX = raw.Min(item => item.X);
        var maxX = raw.Max(item => item.X + item.Width);
        var minY = raw.Min(item => item.Row * RowGap);
        var maxY = raw.Max(item => item.Row * RowGap);
        var graphWidth = maxX - minX;
        var graphHeight = maxY - minY;
        var width = graphWidth + Margin * 2;
        var height = graphHeight + Margin * 2 + 1;
        var offsetX = Margin + (graphWidth - home.Width) / 2 - home.X;
        var offsetY = Margin + (int)Math.Round(graphHeight / 2.0) - home.Row * RowGap - minY;

        var nodes = raw.Select(item => new NetworkMapNode(
                item.Server.Id, item.Server.Hostname, item.Server.Type,
                item.Server.Id == snapshot.HomeServerId,
                item.Server.Id == snapshot.CurrentServerId,
                layers[item.Server.Id], item.X + offsetX,
                item.Row * RowGap + offsetY, item.Width))
            .OrderBy(node => node.Hostname, StringComparer.Ordinal)
            .ToArray();

        return new NetworkMapLayout(nodes, connections, width, height);
    }

    private static double NeighborColumnAverage(
        ServerId id, IReadOnlyDictionary<ServerId, List<ServerId>> neighbors,
        IReadOnlyDictionary<ServerId, int> placedColumns)
    {
        var columns = neighbors[id].Where(placedColumns.ContainsKey)
            .Select(neighbor => placedColumns[neighbor]).ToArray();
        return columns.Length == 0 ? 1 : columns.Average();
    }

    private static Dictionary<ServerId, int> CalculateLayers(
        ServerId homeId, IReadOnlyDictionary<ServerId, List<ServerId>> neighbors)
    {
        var layers = new Dictionary<ServerId, int> { [homeId] = 0 };
        var queue = new Queue<ServerId>();
        queue.Enqueue(homeId);
        while (queue.TryDequeue(out var current))
        {
            foreach (var neighbor in neighbors[current].OrderBy(id => id.ToString(), StringComparer.Ordinal))
            {
                if (layers.ContainsKey(neighbor))
                    continue;
                layers[neighbor] = layers[current] + 1;
                queue.Enqueue(neighbor);
            }
        }
        return layers;
    }

    internal static string Label(DiscoveredNetworkServer server, DiscoveredNetworkSnapshot snapshot)
    {
        var marker = server.Id == snapshot.CurrentServerId ? ">" : " ";
        var type = server.Type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"[{marker}{type}] {server.Hostname}";
    }
}
