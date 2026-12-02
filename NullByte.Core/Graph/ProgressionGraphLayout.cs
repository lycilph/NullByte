namespace NullByte.Core.Graph;

/// <summary>A progression node supplied to the progression-specific layout.</summary>
public sealed record ProgressionGraphNode(string Id, string SortKey);

/// <summary>A directed progression relationship. Secondary edges affect ordering, not layers.</summary>
public sealed record ProgressionGraphConnection(string FromNodeId, string ToNodeId, bool AffectsLayering = true);

/// <summary>The logical layer and vertical track assigned to a progression node.</summary>
public sealed record ProgressionGraphPosition(string NodeId, int Layer, int Track);

/// <summary>The result of arranging a directed progression graph.</summary>
public sealed record ProgressionGraphLayoutResult(IReadOnlyList<ProgressionGraphPosition> Nodes);

/// <summary>
/// Arranges progression as a left-to-right directed acyclic graph. Primary progression
/// relationships determine layers; secondary relationships only help order nodes.
/// </summary>
public static class ProgressionGraphLayout
{
    private const int SweepCount = 4;

    public static ProgressionGraphLayoutResult Create(
        IReadOnlyList<ProgressionGraphNode> nodes,
        IReadOnlyList<ProgressionGraphConnection> connections)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(connections);

        var nodeById = new Dictionary<string, ProgressionGraphNode>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            ArgumentNullException.ThrowIfNull(node);
            ArgumentException.ThrowIfNullOrWhiteSpace(node.Id);
            ArgumentNullException.ThrowIfNull(node.SortKey);
            if (!nodeById.TryAdd(node.Id, node))
                throw new ArgumentException($"Duplicate progression node id '{node.Id}'.", nameof(nodes));
        }

        var edges = connections
            .Where(edge => edge is not null && !string.IsNullOrWhiteSpace(edge.FromNodeId) &&
                           !string.IsNullOrWhiteSpace(edge.ToNodeId) && edge.FromNodeId != edge.ToNodeId &&
                           nodeById.ContainsKey(edge.FromNodeId) && nodeById.ContainsKey(edge.ToNodeId))
            .Distinct()
            .OrderBy(edge => nodeById[edge.FromNodeId].SortKey, StringComparer.Ordinal)
            .ThenBy(edge => nodeById[edge.ToNodeId].SortKey, StringComparer.Ordinal)
            .ThenBy(edge => edge.FromNodeId, StringComparer.Ordinal)
            .ThenBy(edge => edge.ToNodeId, StringComparer.Ordinal)
            .ToArray();

        var primaryEdges = edges.Where(edge => edge.AffectsLayering).ToArray();
        var outgoing = nodeById.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var indegree = nodeById.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var edge in primaryEdges)
        {
            outgoing[edge.FromNodeId].Add(edge.ToNodeId);
            indegree[edge.ToNodeId]++;
        }

        var comparer = Comparer<string>.Create((left, right) =>
        {
            var bySortKey = StringComparer.Ordinal.Compare(nodeById[left].SortKey, nodeById[right].SortKey);
            return bySortKey != 0 ? bySortKey : StringComparer.Ordinal.Compare(left, right);
        });
        var ready = new SortedSet<string>(comparer);
        foreach (var (id, count) in indegree)
            if (count == 0)
                ready.Add(id);

        var layers = nodeById.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var topologicalOrder = new List<string>(nodeById.Count);
        while (ready.Count > 0)
        {
            var current = ready.Min!;
            ready.Remove(current);
            topologicalOrder.Add(current);
            foreach (var target in outgoing[current])
            {
                layers[target] = Math.Max(layers[target], layers[current] + 1);
                indegree[target]--;
                if (indegree[target] == 0)
                    ready.Add(target);
            }
        }

        // Invalid cyclic content should still produce a stable, usable arrangement.
        // Nodes in a cycle remain grouped after all acyclic predecessors have been placed.
        if (topologicalOrder.Count != nodeById.Count)
        {
            var placed = topologicalOrder.ToHashSet(StringComparer.Ordinal);
            var fallbackLayer = placed.Count == 0 ? 0 : layers.Values.Max() + 1;
            foreach (var id in nodeById.Keys.Where(id => !placed.Contains(id)).OrderBy(id => nodeById[id].SortKey, StringComparer.Ordinal).ThenBy(id => id, StringComparer.Ordinal))
                layers[id] = fallbackLayer;
        }

        var orderedLayers = nodeById.Keys.GroupBy(id => layers[id]).OrderBy(group => group.Key)
            .ToDictionary(group => group.Key, group => group.OrderBy(id => nodeById[id].SortKey, StringComparer.Ordinal)
                .ThenBy(id => id, StringComparer.Ordinal).ToList());
        MinimiseCrossings(orderedLayers, edges, nodeById);

        var positions = orderedLayers.SelectMany(pair => pair.Value.Select((id, track) =>
                new ProgressionGraphPosition(id, pair.Key, track)))
            .ToArray();
        return new ProgressionGraphLayoutResult(positions);
    }

    private static void MinimiseCrossings(
        IDictionary<int, List<string>> layers,
        IReadOnlyList<ProgressionGraphConnection> edges,
        IReadOnlyDictionary<string, ProgressionGraphNode> nodes)
    {
        if (layers.Count < 2)
            return;

        var neighbors = nodes.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            neighbors[edge.FromNodeId].Add(edge.ToNodeId);
            neighbors[edge.ToNodeId].Add(edge.FromNodeId);
        }

        var maxLayer = layers.Keys.Max();
        for (var sweep = 0; sweep < SweepCount; sweep++)
        {
            for (var layer = 1; layer <= maxLayer; layer++)
                SortByBarycentre(layer, layer - 1, layers, neighbors, nodes);
            for (var layer = maxLayer - 1; layer >= 0; layer--)
                SortByBarycentre(layer, layer + 1, layers, neighbors, nodes);
        }
    }

    private static void SortByBarycentre(
        int layer,
        int referenceLayer,
        IDictionary<int, List<string>> layers,
        IReadOnlyDictionary<string, List<string>> neighbors,
        IReadOnlyDictionary<string, ProgressionGraphNode> nodes)
    {
        if (!layers.TryGetValue(layer, out var current) || !layers.TryGetValue(referenceLayer, out var reference))
            return;

        var referencePositions = reference.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index, StringComparer.Ordinal);
        var originalPositions = current.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index, StringComparer.Ordinal);
        layers[layer] = current.Select(id =>
            {
                var positions = neighbors[id].Where(referencePositions.ContainsKey)
                    .Select(neighbor => referencePositions[neighbor]).ToArray();
                return (Id: id, Score: positions.Length == 0 ? originalPositions[id] : positions.Average(), Original: originalPositions[id]);
            })
            .OrderBy(item => item.Score)
            .ThenBy(item => item.Original)
            .ThenBy(item => nodes[item.Id].SortKey, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Select(item => item.Id).ToList();
    }
}
