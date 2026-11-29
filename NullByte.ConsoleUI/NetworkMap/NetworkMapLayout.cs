using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>A server's position in the home-centred network map.</summary>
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

/// <summary>A deterministic, home-rooted radial arrangement of a discovered network.</summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height)
{
    private const double CharacterAspectRatio = 0.55;
    private const int MinimumRingRadius = 9;
    private const int RingGap = 5;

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

        var disconnectedLayer = layers.Values.Max() + 1;
        foreach (var server in snapshot.Servers.Where(server => !layers.ContainsKey(server.Id))
                     .OrderBy(server => server.Hostname, StringComparer.Ordinal))
            layers[server.Id] = disconnectedLayer;

        var home = servers[snapshot.HomeServerId];
        var homeLabel = GetLabel(home, snapshot);
        var positions = new List<(DiscoveredNetworkServer Server, int Layer, int X, int Y, int Width)>
        {
            (home, 0, 0, 0, homeLabel.Length)
        };

        var maxRadius = 0.0;
        foreach (var group in snapshot.Servers.Where(server => server.Id != snapshot.HomeServerId)
                     .GroupBy(server => layers[server.Id]).OrderBy(group => group.Key))
        {
            var ordered = group.OrderBy(server => server.Hostname, StringComparer.Ordinal).ToArray();
            var maxLabelWidth = ordered.Max(server => GetLabel(server, snapshot).Length);
            var ringRadius = Math.Max(MinimumRingRadius, ordered.Length * (maxLabelWidth + 4) / (2 * Math.PI));
            var radius = maxRadius + ringRadius + RingGap;
            maxRadius = radius;

            for (var index = 0; index < ordered.Length; index++)
            {
                var angle = -Math.PI / 2 + (2 * Math.PI * index / ordered.Length);
                var x = (int)Math.Round(Math.Cos(angle) * radius);
                var y = (int)Math.Round(Math.Sin(angle) * radius * CharacterAspectRatio);
                var label = GetLabel(ordered[index], snapshot);
                positions.Add((ordered[index], group.Key, x - label.Length / 2, y, label.Length));
            }
        }

        var minX = positions.Min(position => position.X);
        var minY = positions.Min(position => position.Y);
        var nodes = positions.Select(position => new NetworkMapNode(
            position.Server.Id,
            position.Server.Hostname,
            position.Server.Type,
            position.Server.Id == snapshot.HomeServerId,
            position.Server.Id == snapshot.CurrentServerId,
            position.Layer,
            position.X - minX,
            position.Y - minY,
            position.Width)).ToArray();

        return new NetworkMapLayout(
            nodes,
            snapshot.Connections.Where(connection =>
                servers.ContainsKey(connection.FirstServerId) && servers.ContainsKey(connection.SecondServerId)).ToArray(),
            nodes.Max(node => node.X + node.Width),
            nodes.Max(node => node.Y) + 1);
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
