namespace NullByte.Core.Graph;

/// <summary>A node supplied to the shared network graph layout algorithm.</summary>
public sealed record NetworkGraphNode(string Id, string SortKey);

/// <summary>An undirected edge between two graph nodes.</summary>
public sealed record NetworkGraphConnection(string FirstNodeId, string SecondNodeId);

/// <summary>The logical layer and track assigned to a graph node.</summary>
public sealed record NetworkGraphPosition(string NodeId, int Layer, int Track);

/// <summary>The logical result of laying out a network graph.</summary>
public sealed record NetworkGraphLayoutResult(
    IReadOnlyList<NetworkGraphPosition> Nodes,
    IReadOnlyList<NetworkGraphConnection> Connections);

/// <summary>
/// Assigns breadth-first layers and vertical tracks, then uses barycentre sweeps
/// to reduce crossings between adjacent layers.
/// </summary>
public static class NetworkGraphLayout
{
    private const int SweepCount = 4;

    public static NetworkGraphLayoutResult Create(
        IReadOnlyList<NetworkGraphNode> nodes,
        IReadOnlyList<NetworkGraphConnection> connections,
        string rootNodeId)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootNodeId);

        var nodeById = new Dictionary<string, NetworkGraphNode>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            ArgumentNullException.ThrowIfNull(node);
            ArgumentException.ThrowIfNullOrWhiteSpace(node.Id);
            ArgumentNullException.ThrowIfNull(node.SortKey);
            if (!nodeById.TryAdd(node.Id, node))
                throw new ArgumentException($"Duplicate graph node id '{node.Id}'.", nameof(nodes));
        }

        if (nodeById.Count == 0 || !nodeById.ContainsKey(rootNodeId))
            throw new ArgumentException("The graph must contain its root node.", nameof(rootNodeId));

        var uniqueEdges = new Dictionary<(string First, string Second), NetworkGraphConnection>();
        foreach (var connection in connections)
        {
            ArgumentNullException.ThrowIfNull(connection);
            var first = connection.FirstNodeId;
            var second = connection.SecondNodeId;
            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second) ||
                first == second || !nodeById.ContainsKey(first) || !nodeById.ContainsKey(second))
                continue;

            var key = Canonical(first, second);
            uniqueEdges.TryAdd(key, new NetworkGraphConnection(key.First, key.Second));
        }

        var orderedConnections = uniqueEdges.Values
            .OrderBy(edge => nodeById[edge.FirstNodeId].SortKey, StringComparer.Ordinal)
            .ThenBy(edge => nodeById[edge.SecondNodeId].SortKey, StringComparer.Ordinal)
            .ThenBy(edge => edge.FirstNodeId, StringComparer.Ordinal)
            .ThenBy(edge => edge.SecondNodeId, StringComparer.Ordinal)
            .ToArray();

        var adjacency = nodeById.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var edge in orderedConnections)
        {
            adjacency[edge.FirstNodeId].Add(edge.SecondNodeId);
            adjacency[edge.SecondNodeId].Add(edge.FirstNodeId);
        }

        foreach (var neighbors in adjacency.Values)
            neighbors.Sort((a, b) =>
            {
                var bySortKey = StringComparer.Ordinal.Compare(nodeById[a].SortKey, nodeById[b].SortKey);
                return bySortKey != 0 ? bySortKey : StringComparer.Ordinal.Compare(a, b);
            });

        var allLayers = new Dictionary<string, int>(StringComparer.Ordinal);
        var allTracks = new Dictionary<string, int>(StringComparer.Ordinal);
        var globalTrackOffset = 0;
        var componentSeeds = new[] { rootNodeId }
            .Concat(nodeById.Keys.Where(id => id != rootNodeId)
                .OrderBy(id => nodeById[id].SortKey, StringComparer.Ordinal)
                .ThenBy(id => id, StringComparer.Ordinal));

        foreach (var seed in componentSeeds)
        {
            if (allLayers.ContainsKey(seed))
                continue;

            var componentLayers = BuildComponent(seed, adjacency);
            var orderedLayers = componentLayers
                .GroupBy(pair => pair.Value)
                .OrderBy(group => group.Key)
                .ToDictionary(group => group.Key,
                    group => group.Select(pair => pair.Key)
                        .OrderBy(id => nodeById[id].SortKey, StringComparer.Ordinal)
                        .ThenBy(id => id, StringComparer.Ordinal).ToList());

            SeparateLayerOneLeaves(orderedLayers, adjacency, componentLayers, nodeById);
            MinimiseCrossings(orderedLayers, adjacency, nodeById);
            var tracks = AssignTracks(orderedLayers, adjacency, componentLayers);
            var minTrack = tracks.Values.Min();
            var maxTrack = tracks.Values.Max();

            foreach (var (id, layer) in componentLayers)
            {
                allLayers[id] = layer;
                allTracks[id] = tracks[id] - minTrack + globalTrackOffset;
            }

            globalTrackOffset += maxTrack - minTrack + 1;
        }

        var positions = nodeById.Values
            .Select(node => new NetworkGraphPosition(node.Id, allLayers[node.Id], allTracks[node.Id]))
            .OrderBy(position => position.Layer)
            .ThenBy(position => position.Track)
            .ThenBy(position => nodeById[position.NodeId].SortKey, StringComparer.Ordinal)
            .ThenBy(position => position.NodeId, StringComparer.Ordinal)
            .ToArray();

        return new NetworkGraphLayoutResult(positions, orderedConnections);
    }

    private static (string First, string Second) Canonical(string first, string second)
        => StringComparer.Ordinal.Compare(first, second) <= 0 ? (first, second) : (second, first);

    private static Dictionary<string, int> BuildComponent(
        string seed,
        IReadOnlyDictionary<string, List<string>> adjacency)
    {
        var layers = new Dictionary<string, int>(StringComparer.Ordinal) { [seed] = 0 };
        var queue = new Queue<string>();
        queue.Enqueue(seed);
        while (queue.TryDequeue(out var current))
        {
            foreach (var neighbor in adjacency[current])
            {
                if (layers.ContainsKey(neighbor))
                    continue;
                layers[neighbor] = layers[current] + 1;
                queue.Enqueue(neighbor);
            }
        }
        return layers;
    }

    private static void SeparateLayerOneLeaves(
        IDictionary<int, List<string>> layers,
        IReadOnlyDictionary<string, List<string>> adjacency,
        IReadOnlyDictionary<string, int> layerOf,
        IReadOnlyDictionary<string, NetworkGraphNode> nodes)
    {
        if (!layers.TryGetValue(1, out var firstLayer) || firstLayer.Count <= 2)
            return;

        var leaves = firstLayer.Where(id => adjacency[id].Count == 1 &&
                                             !adjacency[id].Any(neighbor => layerOf[neighbor] >= 2))
            .OrderBy(id => nodes[id].SortKey, StringComparer.Ordinal)
            .ThenBy(id => id, StringComparer.Ordinal).ToList();
        var leafSet = leaves.ToHashSet(StringComparer.Ordinal);
        var spine = firstLayer.Where(id => !leafSet.Contains(id))
            .OrderBy(id => nodes[id].SortKey, StringComparer.Ordinal)
            .ThenBy(id => id, StringComparer.Ordinal).ToList();
        var even = leaves.Where((_, index) => index % 2 == 0);
        var odd = leaves.Where((_, index) => index % 2 != 0);
        layers[1] = even.Concat(spine).Concat(odd).ToList();
    }

    private static void MinimiseCrossings(
        IDictionary<int, List<string>> layers,
        IReadOnlyDictionary<string, List<string>> adjacency,
        IReadOnlyDictionary<string, NetworkGraphNode> nodes)
    {
        var maxLayer = layers.Keys.Max();
        for (var sweep = 0; sweep < SweepCount; sweep++)
        {
            for (var layer = 1; layer <= maxLayer; layer++)
            {
                if (layer == 1)
                    continue;
                SortByBarycentre(layer, layer - 1, layers, adjacency, nodes);
            }

            for (var layer = maxLayer - 1; layer >= 0; layer--)
                SortByBarycentre(layer, layer + 1, layers, adjacency, nodes);
        }
    }

    private static void SortByBarycentre(
        int layer,
        int referenceLayer,
        IDictionary<int, List<string>> layers,
        IReadOnlyDictionary<string, List<string>> adjacency,
        IReadOnlyDictionary<string, NetworkGraphNode> nodes)
    {
        if (!layers.TryGetValue(layer, out var current) ||
            !layers.TryGetValue(referenceLayer, out var reference))
            return;

        var referencePositions = reference.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index, StringComparer.Ordinal);
        var originalPositions = current.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index, StringComparer.Ordinal);

        var sorted = current.Select(id =>
            {
                var positions = adjacency[id].Where(referencePositions.ContainsKey)
                    .Select(neighbor => referencePositions[neighbor]).ToArray();
                var score = positions.Length == 0 ? originalPositions[id] : positions.Average();
                return (Id: id, Score: score, Original: originalPositions[id]);
            })
            .OrderBy(item => item.Score)
            .ThenBy(item => item.Original)
            .ThenBy(item => nodes[item.Id].SortKey, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Select(item => item.Id)
            .ToList();
        layers[layer] = sorted;
    }

    private static Dictionary<string, int> AssignTracks(
        IReadOnlyDictionary<int, List<string>> layers,
        IReadOnlyDictionary<string, List<string>> adjacency,
        IReadOnlyDictionary<string, int> layerOf)
    {
        var widestLayer = layers.OrderByDescending(pair => pair.Value.Count)
            .ThenBy(pair => pair.Key).First().Key;
        var tracks = new Dictionary<string, int>(StringComparer.Ordinal);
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
            if (!layers.TryGetValue(layer, out var current))
                return;
            var usedTracks = new HashSet<int>();
            foreach (var id in current)
            {
                var neighbors = adjacency[id].Where(neighbor =>
                    layerOf[neighbor] == referenceLayer && tracks.ContainsKey(neighbor)).ToArray();
                var target = neighbors.Length == 0
                    ? current.IndexOf(id)
                    : (int)Math.Round(neighbors.Average(neighbor => tracks[neighbor]));
                var track = Math.Max(0, target);
                while (!usedTracks.Add(track))
                    track++;
                tracks[id] = track;
            }
        }
    }
}
