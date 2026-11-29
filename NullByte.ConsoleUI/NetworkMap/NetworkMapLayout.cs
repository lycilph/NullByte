using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>
/// A server's position in the network map. Coordinates are relative to the map's origin.
/// </summary>
public sealed record NetworkMapNode(
    ServerId Id,
    string Hostname,
    NetworkServerType Type,
    bool IsHome,
    bool IsCurrent,
    int Layer,
    int X,
    int Y,
    int Width);

/// <summary>
/// A deterministic, home-rooted spatial arrangement of a discovered network.
/// </summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height)
{
    private const int NodeSpacing = 4;
    private const int LayerSpacing = 8;

    public static NetworkMapLayout Create(DiscoveredNetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var servers = snapshot.Servers.ToDictionary(server => server.Id);
        if (!servers.ContainsKey(snapshot.HomeServerId))
            throw new ArgumentException("The discovered network must contain the home server.", nameof(snapshot));

        var neighbors = servers.Keys.ToDictionary(id => id, _ => new List<ServerId>());
        foreach (var connection in snapshot.Connections)
        {
            if (!servers.ContainsKey(connection.FirstServerId) || !servers.ContainsKey(connection.SecondServerId))
                continue;

            neighbors[connection.FirstServerId].Add(connection.SecondServerId);
            neighbors[connection.SecondServerId].Add(connection.FirstServerId);
        }

        foreach (var adjacent in neighbors.Values)
            adjacent.Sort((left, right) => StringComparer.Ordinal.Compare(servers[left].Hostname, servers[right].Hostname));

        var layers = new Dictionary<ServerId, int> { [snapshot.HomeServerId] = 0 };
        var pending = new Queue<ServerId>();
        pending.Enqueue(snapshot.HomeServerId);

        while (pending.TryDequeue(out var current))
        {
            foreach (var neighbor in neighbors[current])
            {
                if (layers.ContainsKey(neighbor))
                    continue;

                layers[neighbor] = layers[current] + 1;
                pending.Enqueue(neighbor);
            }
        }

        // Discovered servers may be reachable through a backdoor without a known path from home.
        // Keep them visible in a final, deterministic column rather than silently dropping them.
        var disconnectedLayer = layers.Values.Max() + 1;
        foreach (var server in snapshot.Servers
                     .Where(server => !layers.ContainsKey(server.Id))
                     .OrderBy(server => server.Hostname, StringComparer.Ordinal))
        {
            layers[server.Id] = disconnectedLayer;
        }

        var layerGroups = snapshot.Servers
            .GroupBy(server => layers[server.Id])
            .OrderBy(group => group.Key)
            .ToArray();

        var layerWidths = layerGroups.ToDictionary(
            group => group.Key,
            group => group.Max(server => GetLabel(server, snapshot).Length));

        var layerX = new Dictionary<int, int>();
        var nextX = 0;
        foreach (var group in layerGroups)
        {
            layerX[group.Key] = nextX;
            nextX += layerWidths[group.Key] + LayerSpacing;
        }

        var nodes = new List<NetworkMapNode>(snapshot.Servers.Count);
        foreach (var group in layerGroups)
        {
            var ordered = group.OrderBy(server => server.Hostname, StringComparer.Ordinal).ToArray();
            for (var index = 0; index < ordered.Length; index++)
            {
                var server = ordered[index];
                var label = GetLabel(server, snapshot);
                nodes.Add(new NetworkMapNode(
                    server.Id,
                    server.Hostname,
                    server.Type,
                    server.Id == snapshot.HomeServerId,
                    server.Id == snapshot.CurrentServerId,
                    layers[server.Id],
                    layerX[layers[server.Id]],
                    index * NodeSpacing,
                    label.Length));
            }
        }

        var width = nodes.Count == 0 ? 0 : nodes.Max(node => node.X + node.Width);
        var height = nodes.Count == 0 ? 0 : nodes.Max(node => node.Y) + 1;

        return new NetworkMapLayout(
            nodes,
            snapshot.Connections
                .Where(connection => servers.ContainsKey(connection.FirstServerId) && servers.ContainsKey(connection.SecondServerId))
                .ToArray(),
            width,
            height);
    }

    internal static string GetLabel(DiscoveredNetworkServer server, DiscoveredNetworkSnapshot snapshot)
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
