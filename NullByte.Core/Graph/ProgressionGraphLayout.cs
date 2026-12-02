namespace NullByte.Core.Graph;

public sealed record ProgressionGraphNode(string Id, int Column, string SortKey);
public sealed record ProgressionGraphConnection(string FromNodeId, string ToNodeId);
public sealed record ProgressionGraphPosition(string NodeId, int Column, double Track);
public sealed record ProgressionGraphLayoutResult(IReadOnlyList<ProgressionGraphPosition> Nodes);

/// <summary>Arranges progression nodes in fixed semantic columns, reducing crossings and connection lengths.</summary>
public static class ProgressionGraphLayout
{
    private const int SweepCount = 8;
    private const int PositionIterations = 64;
    private const double InitialPositionWeight = 0.15;
    private const double MinimumTrackSpacing = 1;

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

        var neighbors = nodes.ToDictionary(node => node.Id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            neighbors[edge.FromNodeId].Add(edge.ToNodeId);
            neighbors[edge.ToNodeId].Add(edge.FromNodeId);
        }

        MinimiseCrossings(columns, edges, nodeById, neighbors);
        var tracks = MinimiseConnectionLengths(columns, neighbors);

        var positions = columns.SelectMany(pair => pair.Value.Select(id =>
                new ProgressionGraphPosition(id, pair.Key, tracks[id])))
            .ToArray();
        return new ProgressionGraphLayoutResult(positions);
    }

    private static void MinimiseCrossings(
        IDictionary<int, List<string>> columns,
        IReadOnlyList<ProgressionGraphConnection> edges,
        IReadOnlyDictionary<string, ProgressionGraphNode> nodes,
        IReadOnlyDictionary<string, List<string>> neighbors)
    {
        if (columns.Count < 2 || edges.Count == 0)
            return;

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

    private static Dictionary<string, double> MinimiseConnectionLengths(
        IReadOnlyDictionary<int, List<string>> columns,
        IReadOnlyDictionary<string, List<string>> neighbors)
    {
        var tracks = columns.SelectMany(pair => pair.Value.Select((id, index) => (id, index)))
            .ToDictionary(item => item.id, item => (double)item.index, StringComparer.Ordinal);
        if (neighbors.Values.All(items => items.Count == 0))
            return tracks;

        var initialTracks = new Dictionary<string, double>(tracks, StringComparer.Ordinal);
        var anchorId = columns.OrderBy(pair => pair.Key).First().Value[0];
        var orderedColumns = columns.Keys.Order().ToArray();

        for (var iteration = 0; iteration < PositionIterations; iteration++)
        {
            foreach (var column in orderedColumns)
                UpdateColumn(column, columns, neighbors, tracks, initialTracks, anchorId);
            foreach (var column in orderedColumns.Reverse())
                UpdateColumn(column, columns, neighbors, tracks, initialTracks, anchorId);
        }

        return tracks;
    }

    private static void UpdateColumn(
        int column,
        IReadOnlyDictionary<int, List<string>> columns,
        IReadOnlyDictionary<string, List<string>> neighbors,
        IDictionary<string, double> tracks,
        IReadOnlyDictionary<string, double> initialTracks,
        string anchorId)
    {
        var ids = columns[column];
        var desired = new double[ids.Count];

        for (var index = 0; index < ids.Count; index++)
        {
            var id = ids[index];
            if (id == anchorId)
            {
                desired[index] = 0;
                continue;
            }

            var linked = neighbors[id];
            if (linked.Count == 0)
            {
                desired[index] = initialTracks[id];
                continue;
            }

            desired[index] = (linked.Sum(neighbor => tracks[neighbor]) +
                              initialTracks[id] * InitialPositionWeight) /
                             (linked.Count + InitialPositionWeight);
        }

        var anchorAtStart = ids.Count > 0 && ids[0] == anchorId;
        var firstMovableIndex = anchorAtStart ? 1 : 0;
        if (anchorAtStart)
            tracks[anchorId] = 0;

        var blocks = new List<(int Start, int End, double Sum, int Count)>();
        for (var index = firstMovableIndex; index < ids.Count; index++)
        {
            blocks.Add((index, index, desired[index] - index, 1));
            while (blocks.Count >= 2)
            {
                var left = blocks[^2];
                var right = blocks[^1];
                if (left.Sum / left.Count <= right.Sum / right.Count)
                    break;

                blocks[^2] = (left.Start, right.End, left.Sum + right.Sum, left.Count + right.Count);
                blocks.RemoveAt(blocks.Count - 1);
            }
        }

        foreach (var block in blocks)
        {
            var adjustedTrack = Math.Max(0, block.Sum / block.Count);
            for (var index = block.Start; index <= block.End; index++)
                tracks[ids[index]] = adjustedTrack + index * MinimumTrackSpacing;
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