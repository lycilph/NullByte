using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

public sealed record NetworkMapNode(
    ServerId Id, string Hostname, NetworkServerType Type, bool IsHome, bool IsCurrent,
    int Layer, int X, int Y, int Width, int Track = 0);

/// <summary>Assigns BFS layers and tracks using barycentre crossing minimisation.</summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height,
    IReadOnlyList<DiscoveredNetworkConnection>? TreeConnections = null)
{
    private const int HorizontalGap = 6;
    private const int VerticalGap = 3;
    private const int BoxHeight = 3;
    private const int MarginX = 2;
    private const int MarginY = 1;
    private const int SweepCount = 4;

    public static NetworkMapLayout Create(DiscoveredNetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var servers = snapshot.Servers
            .GroupBy(server => server.Id)
            .Select(group => group.First())
            .ToDictionary(server => server.Id);
        if (!servers.ContainsKey(snapshot.HomeServerId))
            throw new ArgumentException("The discovered network must contain the home server.", nameof(snapshot));

        var edges = new Dictionary<(ServerId First, ServerId Second), DiscoveredNetworkConnection>();
        foreach (var connection in snapshot.Connections)
        {
            if (connection.FirstServerId == connection.SecondServerId ||
                !servers.ContainsKey(connection.FirstServerId) ||
                !servers.ContainsKey(connection.SecondServerId))
                continue;

            var key = Canonical(connection.FirstServerId, connection.SecondServerId);
            edges.TryAdd(key, new DiscoveredNetworkConnection(key.First, key.Second));
        }

        var connections = edges.Values
            .OrderBy(edge => servers[edge.FirstServerId].Hostname, StringComparer.Ordinal)
            .ThenBy(edge => servers[edge.SecondServerId].Hostname, StringComparer.Ordinal)
            .ToArray();
        var adjacency = servers.Keys.ToDictionary(id => id, _ => new List<ServerId>());
        foreach (var edge in connections)
        {
            adjacency[edge.FirstServerId].Add(edge.SecondServerId);
            adjacency[edge.SecondServerId].Add(edge.FirstServerId);
        }

        foreach (var neighbors in adjacency.Values)
            neighbors.Sort((a, b) => StringComparer.Ordinal.Compare(servers[a].Hostname, servers[b].Hostname));

        var allLayers = new Dictionary<ServerId, int>();
        var allTracks = new Dictionary<ServerId, int>();
        var treeEdges = new List<DiscoveredNetworkConnection>();
        var globalTrackOffset = 0;
        var componentSeeds = new[] { snapshot.HomeServerId }
            .Concat(servers.Keys.Where(id => id != snapshot.HomeServerId)
                .OrderBy(id => servers[id].Hostname, StringComparer.Ordinal));

        foreach (var seed in componentSeeds)
        {
            if (allLayers.ContainsKey(seed))
                continue;

            var component = BuildComponent(seed, adjacency, out var parents, out var layers);
            var orderedLayers = layers
                .GroupBy(pair => pair.Value)
                .OrderBy(group => group.Key)
                .ToDictionary(group => group.Key,
                    group => group.Select(pair => pair.Key)
                        .OrderBy(id => servers[id].Hostname, StringComparer.Ordinal).ToList());

            SeparateLayerOneLeaves(orderedLayers, adjacency, layers, servers);
            MinimiseCrossings(orderedLayers, adjacency, servers);
            var tracks = AssignTracks(orderedLayers, adjacency, layers);
            var minTrack = tracks.Values.Min();
            var maxTrack = tracks.Values.Max();

            foreach (var id in component)
            {
                allLayers[id] = layers[id];
                allTracks[id] = tracks[id] - minTrack + globalTrackOffset;
            }

            foreach (var pair in parents)
                treeEdges.Add(new DiscoveredNetworkConnection(pair.Value, pair.Key));

            globalTrackOffset += maxTrack - minTrack + 1;
        }

        var labels = servers.Values.ToDictionary(server => server.Id, server => Label(server, snapshot));
        var boxWidths = labels.ToDictionary(pair => pair.Key, pair => pair.Value.Length + 4);
        var maxLayer = allLayers.Values.Max();
        var columnWidths = new int[maxLayer + 1];
        foreach (var pair in allLayers)
            columnWidths[pair.Value] = Math.Max(columnWidths[pair.Value], boxWidths[pair.Key]);

        var columnX = new int[maxLayer + 1];
        for (var layer = 1; layer <= maxLayer; layer++)
            columnX[layer] = columnX[layer - 1] + columnWidths[layer - 1] + HorizontalGap;

        var nodes = new List<NetworkMapNode>(servers.Count);
        foreach (var server in servers.Values)
        {
            var layer = allLayers[server.Id];
            var track = allTracks[server.Id];
            var boxWidth = boxWidths[server.Id];
            var x = MarginX + columnX[layer] + (columnWidths[layer] - boxWidth) / 2;
            var y = MarginY + track * (BoxHeight + VerticalGap);
            nodes.Add(new NetworkMapNode(server.Id, server.Hostname, server.Type,
                server.Id == snapshot.HomeServerId, server.Id == snapshot.CurrentServerId,
                layer, x, y, boxWidth, track));
        }

        var width = MarginX * 2 + columnWidths.Sum() + HorizontalGap * maxLayer;
        var height = MarginY * 2 + globalTrackOffset * (BoxHeight + VerticalGap);
        return new NetworkMapLayout(
            nodes.OrderBy(node => node.Layer).ThenBy(node => node.Track)
                .ThenBy(node => node.Hostname, StringComparer.Ordinal).ToArray(),
            connections, width, height, treeEdges);
    }

    private static (ServerId First, ServerId Second) Canonical(ServerId first, ServerId second)
        => StringComparer.Ordinal.Compare(first.ToString(), second.ToString()) <= 0
            ? (first, second)
            : (second, first);

    private static List<ServerId> BuildComponent(
        ServerId seed,
        IReadOnlyDictionary<ServerId, List<ServerId>> adjacency,
        out Dictionary<ServerId, ServerId> parents,
        out Dictionary<ServerId, int> layers)
    {
        parents = [];
        layers = new Dictionary<ServerId, int> { [seed] = 0 };
        var component = new List<ServerId>();
        var queue = new Queue<ServerId>();
        queue.Enqueue(seed);
        while (queue.TryDequeue(out var current))
        {
            component.Add(current);
            foreach (var neighbor in adjacency[current])
            {
                if (layers.ContainsKey(neighbor))
                    continue;
                parents[neighbor] = current;
                layers[neighbor] = layers[current] + 1;
                queue.Enqueue(neighbor);
            }
        }
        return component;
    }

    private static void SeparateLayerOneLeaves(
        IDictionary<int, List<ServerId>> layers,
        IReadOnlyDictionary<ServerId, List<ServerId>> adjacency,
        IReadOnlyDictionary<ServerId, int> layerOf,
        IReadOnlyDictionary<ServerId, DiscoveredNetworkServer> servers)
    {
        if (!layers.TryGetValue(1, out var firstLayer) || firstLayer.Count <= 2)
            return;

        var leaves = firstLayer.Where(id => adjacency[id].Count == 1 &&
                                             !adjacency[id].Any(neighbor => layerOf[neighbor] >= 2))
            .OrderBy(id => servers[id].Hostname, StringComparer.Ordinal).ToList();
        var leafSet = leaves.ToHashSet();
        var spine = firstLayer.Where(id => !leafSet.Contains(id))
            .OrderBy(id => servers[id].Hostname, StringComparer.Ordinal).ToList();
        var even = leaves.Where((_, index) => index % 2 == 0);
        var odd = leaves.Where((_, index) => index % 2 != 0);
        layers[1] = even.Concat(spine).Concat(odd).ToList();
    }

    private static void MinimiseCrossings(
        IDictionary<int, List<ServerId>> layers,
        IReadOnlyDictionary<ServerId, List<ServerId>> adjacency,
        IReadOnlyDictionary<ServerId, DiscoveredNetworkServer> servers)
    {
        var maxLayer = layers.Keys.Max();
        for (var sweep = 0; sweep < SweepCount; sweep++)
        {
            for (var layer = 1; layer <= maxLayer; layer++)
            {
                if (layer == 1)
                    continue; // Preserve the outer-leaf arrangement.
                SortByBarycentre(layer, layer - 1, layers, adjacency, servers);
            }

            for (var layer = maxLayer - 1; layer >= 0; layer--)
                SortByBarycentre(layer, layer + 1, layers, adjacency, servers);
        }
    }

    private static void SortByBarycentre(
        int layer,
        int referenceLayer,
        IDictionary<int, List<ServerId>> layers,
        IReadOnlyDictionary<ServerId, List<ServerId>> adjacency,
        IReadOnlyDictionary<ServerId, DiscoveredNetworkServer> servers)
    {
        if (!layers.TryGetValue(layer, out var nodes) ||
            !layers.TryGetValue(referenceLayer, out var reference))
            return;

        var referencePositions = reference.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        var originalPositions = nodes.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);

        var sorted = nodes.Select(id =>
            {
                var positions = adjacency[id].Where(referencePositions.ContainsKey)
                    .Select(neighbor => referencePositions[neighbor]).ToArray();
                var score = positions.Length == 0 ? originalPositions[id] : positions.Average();
                return (Id: id, Score: score, Original: originalPositions[id]);
            })
            .OrderBy(item => item.Score)
            .ThenBy(item => item.Original)
            .ThenBy(item => servers[item.Id].Hostname, StringComparer.Ordinal)
            .Select(item => item.Id)
            .ToList();
        layers[layer] = sorted;
    }

    private static Dictionary<ServerId, int> AssignTracks(
        IReadOnlyDictionary<int, List<ServerId>> layers,
        IReadOnlyDictionary<ServerId, List<ServerId>> adjacency,
        IReadOnlyDictionary<ServerId, int> layerOf)
    {
        var widestLayer = layers.OrderByDescending(pair => pair.Value.Count)
            .ThenBy(pair => pair.Key).First().Key;
        var tracks = new Dictionary<ServerId, int>();
        for (var index = 0; index < layers[widestLayer].Count; index++)
            tracks[layers[widestLayer][index]] = index;

        for (var layer = widestLayer + 1; layer <= layers.Keys.Max(); layer++)
            AssignLayer(layer, layer - 1);
        for (var layer = widestLayer - 1; layer >= 0; layer--)
            AssignLayer(layer, layer + 1);

        if (layers[0].Count == 1)
        {
            var root = layers[0][0];
            var spineNeighbors = adjacency[root].Where(id => layerOf[id] == 1 &&
                adjacency[id].Any(next => layerOf[next] >= 2) && tracks.ContainsKey(id)).ToArray();
            var reference = spineNeighbors.Length > 0
                ? spineNeighbors
                : adjacency[root].Where(tracks.ContainsKey).ToArray();
            if (reference.Length > 0)
                tracks[root] = (int)Math.Floor(reference.Average(id => tracks[id]));
        }

        return tracks;

        void AssignLayer(int layer, int referenceLayer)
        {
            if (!layers.TryGetValue(layer, out var nodes))
                return;
            var usedTracks = new HashSet<int>();
            foreach (var id in nodes)
            {
                var neighbors = adjacency[id].Where(neighbor =>
                    layerOf[neighbor] == referenceLayer && tracks.ContainsKey(neighbor)).ToArray();
                var target = neighbors.Length == 0
                    ? nodes.IndexOf(id)
                    : (int)Math.Round(neighbors.Average(neighbor => tracks[neighbor]));
                var track = Math.Max(0, target);
                while (!usedTracks.Add(track))
                    track++;
                tracks[id] = track;
            }
        }
    }

    internal static string Label(DiscoveredNetworkServer server, DiscoveredNetworkSnapshot snapshot)
    {
        var marker = server.Id == snapshot.CurrentServerId ? "@" :
            server.Id == snapshot.HomeServerId ? "#" : " ";
        var type = server.Type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"{marker}[{type}] {server.Hostname}";
    }
}
