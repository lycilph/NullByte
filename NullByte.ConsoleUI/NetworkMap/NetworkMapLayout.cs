using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

public sealed record NetworkMapNode(
    ServerId Id, string Hostname, NetworkServerType Type, bool IsHome, bool IsCurrent,
    int Layer, int X, int Y, int Width);

/// <summary>A deterministic, home-centred tree layout with branches arranged around the root.</summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height,
    IReadOnlyList<DiscoveredNetworkConnection>? TreeConnections = null)
{
    private const int HorizontalGap = 7;
    private const int VerticalGap = 4;
    private const int Margin = 5;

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

        foreach (var adjacent in neighbors.Values)
            adjacent.Sort((a, b) => StringComparer.Ordinal.Compare(servers[a].Hostname, servers[b].Hostname));

        var parents = new Dictionary<ServerId, ServerId>();
        var layers = new Dictionary<ServerId, int> { [snapshot.HomeServerId] = 0 };
        var queue = new Queue<ServerId>();
        queue.Enqueue(snapshot.HomeServerId);
        while (queue.TryDequeue(out var current))
        {
            foreach (var neighbor in neighbors[current])
            {
                if (layers.ContainsKey(neighbor))
                    continue;
                parents[neighbor] = current;
                layers[neighbor] = layers[current] + 1;
                queue.Enqueue(neighbor);
            }
        }

        var disconnected = snapshot.Servers
            .Where(server => !layers.ContainsKey(server.Id))
            .OrderBy(server => server.Hostname, StringComparer.Ordinal)
            .ToArray();
        var disconnectedLayer = layers.Values.Max() + 1;
        foreach (var server in disconnected)
            layers[server.Id] = disconnectedLayer;

        // Disconnected nodes are shown as separate one-node branches.
        var roots = neighbors[snapshot.HomeServerId]
            .Select(id => (Id: id, IsDisconnected: false))
            .Concat(disconnected.Select(server => (Id: server.Id, IsDisconnected: true)))
            .OrderBy(item => servers[item.Id].Hostname, StringComparer.Ordinal)
            .ToArray();

        var children = servers.Keys.ToDictionary(id => id, _ => new List<ServerId>());
        foreach (var pair in parents)
            children[pair.Value].Add(pair.Key);

        var leafY = new Dictionary<ServerId, double>();
        var nextLeaf = 0;
        foreach (var root in roots)
            AssignLeaves(root.Id);

        void AssignLeaves(ServerId id)
        {
            if (children[id].Count == 0)
            {
                leafY[id] = nextLeaf++ * VerticalGap;
                return;
            }

            foreach (var child in children[id])
                AssignLeaves(child);
            leafY[id] = children[id].Average(child => leafY[child]);
        }

        var rootY = leafY.Count == 0 ? 0 : (leafY.Values.Min() + leafY.Values.Max()) / 2.0;
        var maxLayer = layers.Values.Max();
        var leftWidths = new int[maxLayer + 1];
        var rightWidths = new int[maxLayer + 1];
        foreach (var server in snapshot.Servers)
        {
            var width = Label(server, snapshot).Length;
            if (server.Id == snapshot.HomeServerId)
                continue;
            var branchIndex = roots.ToList().FindIndex(root => IsInBranch(server.Id, root.Id));
            var isLeft = branchIndex % 2 == 0;
            var target = isLeft ? leftWidths : rightWidths;
            target[layers[server.Id]] = Math.Max(target[layers[server.Id]], width);
        }

        bool IsInBranch(ServerId id, ServerId branchRoot)
        {
            var cursor = id;
            while (parents.TryGetValue(cursor, out var parent))
            {
                if (parent == branchRoot)
                    return true;
                cursor = parent;
            }
            return id == branchRoot;
        }

        var home = servers[snapshot.HomeServerId];
        var homeWidth = Label(home, snapshot).Length;
        var leftOffsets = new int[maxLayer + 1];
        var rightOffsets = new int[maxLayer + 1];
        for (var layer = 2; layer <= maxLayer; layer++)
        {
            leftOffsets[layer] = leftOffsets[layer - 1] + leftWidths[layer - 1] + HorizontalGap;
            rightOffsets[layer] = rightOffsets[layer - 1] + rightWidths[layer - 1] + HorizontalGap;
        }

        var leftExtent = leftOffsets[maxLayer] + leftWidths[maxLayer];
        var rightExtent = rightOffsets[maxLayer] + rightWidths[maxLayer];
        var halfWidth = Math.Max(homeWidth / 2.0, Math.Max(leftExtent, rightExtent));
        var homeCenter = Margin + (int)Math.Ceiling(halfWidth);
        var graphWidth = (int)Math.Ceiling(halfWidth * 2) + Margin * 2;
        var graphHeight = Math.Max(1, nextLeaf * VerticalGap - VerticalGap) + Margin * 2 + 1;
        var homeY = Margin + (int)Math.Round(rootY - (leafY.Count == 0 ? 0 : leafY.Values.Min()));

        var nodes = new List<NetworkMapNode>(snapshot.Servers.Count);
        foreach (var server in snapshot.Servers)
        {
            var layer = layers[server.Id];
            var width = Label(server, snapshot).Length;
            int x;
            if (server.Id == snapshot.HomeServerId)
                x = homeCenter - width / 2;
            else
            {
                var branchIndex = roots.ToList().FindIndex(root => IsInBranch(server.Id, root.Id));
                var isLeft = branchIndex % 2 == 0;
                x = isLeft
                    ? homeCenter - (int)Math.Ceiling(homeWidth / 2.0) - HorizontalGap - leftOffsets[layer] - width
                    : homeCenter + (int)Math.Ceiling(homeWidth / 2.0) + HorizontalGap + rightOffsets[layer];
            }

            var y = Margin + (int)Math.Round(leafY.GetValueOrDefault(server.Id, rootY));
            nodes.Add(new NetworkMapNode(server.Id, server.Hostname, server.Type,
                server.Id == snapshot.HomeServerId, server.Id == snapshot.CurrentServerId,
                layer, x, y, width));
        }

        // Translate the entire graph so the home server sits at the canvas centre.
        var homeNode = nodes.Single(node => node.IsHome);
        var verticalOffset = graphHeight / 2 - homeNode.Y;
        nodes = nodes.Select(node => node with { Y = node.Y + verticalOffset }).ToList();
        var treeConnections = parents.Select(pair =>
            new DiscoveredNetworkConnection(pair.Value, pair.Key)).ToArray();

        return new NetworkMapLayout(
            nodes.OrderBy(node => node.Hostname, StringComparer.Ordinal).ToArray(),
            connections, graphWidth, graphHeight, treeConnections);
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
