namespace NullByte.Core.Graph;

public sealed record ProgressionGraphNode(string Id, int Column, string SortKey);
public sealed record ProgressionGraphConnection(string FromNodeId, string ToNodeId);
public sealed record ProgressionGraphPosition(string NodeId, int Column, int Track);
public sealed record ProgressionGraphLayoutResult(IReadOnlyList<ProgressionGraphPosition> Nodes);

/// <summary>Arranges progression nodes in fixed semantic columns and reduces edge crossings.</summary>
public static class ProgressionGraphLayout
{
    private const int SweepCount = 8;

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
            if (node.Column < 0)
                throw new ArgumentOutOfRangeException(nameof(nodes), $"Node '{node.Id}' has a negative column.");
            if (!nodeById.TryAdd(node.Id, node))
                throw new ArgumentException($"Duplicate progression node id '{node.Id}'.", nameof(nodes));
        }

        var edges = connections
            .Where(edge => edge is not null &&
                           !string.IsNullOrWhiteSpace(edge.FromNodeId) &&
                           !string.IsNullOrWhiteSpace(edge.ToNodeId) &&
                           edge.FromNodeId != edge.ToNodeId &&
                           nodeById.ContainsKey(edge.FromNodeId) &&
                           nodeById.ContainsKey(edge.ToNodeId))
            .Distinct()
            .OrderBy(edge => edge.FromNodeId, StringComparer.Ordinal)
            .ThenBy(edge => edge.ToNodeId, StringComparer.Ordinal)
            .ToArray();

        var columns = nodeById.Values
            .GroupBy(node => node.Column)
            .OrderBy(group => group.Key)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(node => node.SortKey, StringComparer.Ordinal)
                    .ThenBy(node => node.Id, StringComparer.Ordinal)
                    .Select(node => node.Id)
                    .ToList());

        MinimiseCrossings(columns, edges, nodeById);

        var positions = columns.SelectMany(pair => pair.Value.Select((id, track) =>
                new ProgressionGraphPosition(id, pair.Key, track)))
            .ToArray();
        return new ProgressionGraphLayoutResult(positions);
    }

    private static void MinimiseCrossings(
        IDictionary<int, List<string>> columns,
        IReadOnlyList<ProgressionGraphConnection> edges,
        IReadOnlyDictionary<string, ProgressionGraphNode> nodes)
    {
        if (columns.Count < 2 || edges.Count == 0)
            return;

        var neighbors = nodes.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            neighbors[edge.FromNodeId].Add(edge.ToNodeId);
            neighbors[edge.ToNodeId].Add(edge.FromNodeId);
        }

        var columnByNode = nodes.Values.ToDictionary(node => node.Id, node => node.Column, StringComparer.Ordinal);
        var anchors = FindComponentAnchors(nodes.Keys, neighbors, columnByNode);
        var columnNumbers = columns.Keys.Order().ToArray();

        for (var sweep = 0; sweep < SweepCount; sweep++)
        {
            foreach (var column in columnNumbers)
                SortByBarycentre(column, columns, neighbors, columnByNode, anchors);
            foreach (var column in columnNumbers.Reverse())
                SortByBarycentre(column, columns, neighbors, columnByNode, anchors);
        }
    }

    private static HashSet<string> FindComponentAnchors(
        IEnumerable<string> nodeIds,
        IReadOnlyDictionary<string, List<string>> neighbors,
        IReadOnlyDictionary<string, int> columnByNode)
    {
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        foreach (var start in nodeIds.OrderBy(id => id, StringComparer.Ordinal))
        {
            if (!visited.Add(start))
                continue;

            var component = new List<string>();
            var pending = new Queue<string>();
            pending.Enqueue(start);
            while (pending.TryDequeue(out var current))
            {
                component.Add(current);
                foreach (var neighbor in neighbors[current])
                    if (visited.Add(neighbor))
                        pending.Enqueue(neighbor);
            }

            var firstColumn = component.Min(id => columnByNode[id]);
            foreach (var id in component.Where(id => columnByNode[id] == firstColumn))
                anchors.Add(id);
        }

        return anchors;
    }

    private static void SortByBarycentre(
        int column,
        IDictionary<int, List<string>> columns,
        IReadOnlyDictionary<string, List<string>> neighbors,
        IReadOnlyDictionary<string, int> columnByNode,
        IReadOnlySet<string> anchors)
    {
        var current = columns[column];
        if (current.Count < 2 || current.All(anchors.Contains))
            return;

        var positions = columns.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Select((id, index) => (id, index))
                .ToDictionary(item => item.id, item => item.index, StringComparer.Ordinal));
        var originalPositions = current.Select((id, index) => (id, index))
            .ToDictionary(item => item.id, item => item.index, StringComparer.Ordinal);

        var movableSlots = current.Select((id, index) => (id, index))
            .Where(item => !anchors.Contains(item.id))
            .Select(item => item.index)
            .ToArray();
        var movableNodes = current.Where(id => !anchors.Contains(id))
            .Select(id =>
            {
                var linkedPositions = neighbors[id]
                    .Where(neighbor => columnByNode[neighbor] != column)
                    .Select(neighbor =>
                    {
                        var neighborColumn = columnByNode[neighbor];
                        var count = columns[neighborColumn].Count;
                        return count <= 1 ? 0d : (double)positions[neighborColumn][neighbor] / (count - 1);
                    })
                    .ToArray();

                var score = linkedPositions.Length == 0
                    ? (current.Count <= 1 ? 0d : (double)originalPositions[id] / (current.Count - 1))
                    : linkedPositions.Average();
                return (Id: id, Score: score, Original: originalPositions[id]);
            })
            .OrderBy(item => item.Score)
            .ThenBy(item => item.Original)
            .Select(item => item.Id)
            .ToArray();

        var reordered = current.ToArray();
        for (var index = 0; index < movableSlots.Length; index++)
            reordered[movableSlots[index]] = movableNodes[index];
        columns[column] = reordered.ToList();
    }
}