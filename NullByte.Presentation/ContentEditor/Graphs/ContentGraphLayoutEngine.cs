namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed record ContentGraphLayout(
    IReadOnlyDictionary<string, ContentGraphPoint> Positions,
    IReadOnlyDictionary<string, int> Layers,
    double Width,
    double Height);

/// <summary>
/// Deterministic left-to-right layered layout shared by the editable content graphs.
/// </summary>
public static class ContentGraphLayoutEngine
{
    public const double NodeWidth = 220;
    public const double NodeHeight = 76;
    public const double LayerSpacing = 280;
    public const double RowPitch = 102;
    public const double OriginX = 56;
    public const double OriginY = 56;
    public const double Margin = 56;

    public static ContentGraphLayout Compute(ContentGraphProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        return Compute(
            projection.Nodes.Select(node => node.Id).ToArray(),
            projection.Edges.Select(edge => (edge.SourceId, edge.TargetId)).ToArray());
    }

    public static ContentGraphLayout Compute(
        IReadOnlyList<string> nodeIds,
        IReadOnlyList<(string SourceId, string TargetId)> edges)
    {
        ArgumentNullException.ThrowIfNull(nodeIds);
        ArgumentNullException.ThrowIfNull(edges);
        if (nodeIds.Count == 0)
            return new ContentGraphLayout(
                new Dictionary<string, ContentGraphPoint>(StringComparer.Ordinal),
                new Dictionary<string, int>(StringComparer.Ordinal),
                0,
                0);

        var orderedIds = nodeIds.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var known = orderedIds.ToHashSet(StringComparer.Ordinal);
        var outgoing = orderedIds.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var incomingCount = orderedIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var (source, target) in edges
            .Where(edge => known.Contains(edge.SourceId) && known.Contains(edge.TargetId))
            .Distinct()
            .OrderBy(edge => edge.SourceId, StringComparer.Ordinal)
            .ThenBy(edge => edge.TargetId, StringComparer.Ordinal))
        {
            if (!outgoing[source].Contains(target, StringComparer.Ordinal))
                outgoing[source].Add(target);
            incomingCount[target]++;
        }

        var layers = orderedIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var remainingIncoming = new Dictionary<string, int>(incomingCount, StringComparer.Ordinal);
        var ready = new SortedSet<string>(
            orderedIds.Where(id => remainingIncoming[id] == 0),
            StringComparer.Ordinal);
        var processed = 0;
        while (ready.Count > 0)
        {
            var current = ready.Min!;
            ready.Remove(current);
            processed++;
            foreach (var target in outgoing[current].OrderBy(id => id, StringComparer.Ordinal))
            {
                layers[target] = Math.Max(layers[target], layers[current] + 1);
                remainingIncoming[target]--;
                if (remainingIncoming[target] == 0)
                    ready.Add(target);
            }
        }

        if (processed < orderedIds.Length)
        {
            var cycleLayer = layers.Values.Max() + 1;
            foreach (var id in orderedIds.Where(id => remainingIncoming[id] > 0))
                layers[id] = cycleLayer;
        }

        var groups = orderedIds
            .GroupBy(id => layers[id])
            .OrderBy(group => group.Key)
            .Select(group => group.OrderBy(id => id, StringComparer.Ordinal).ToArray())
            .ToArray();
        var maxGroup = groups.Length == 0 ? 0 : groups.Max(group => group.Length);
        var positions = new Dictionary<string, ContentGraphPoint>(StringComparer.Ordinal);
        var layerIndex = 0;
        foreach (var group in groups)
        {
            var startY = OriginY + (maxGroup - group.Length) * RowPitch / 2d;
            for (var index = 0; index < group.Length; index++)
            {
                positions[group[index]] = new ContentGraphPoint(
                    OriginX + layerIndex * LayerSpacing,
                    startY + index * RowPitch);
            }
            layerIndex++;
        }

        var width = positions.Count == 0
            ? 0
            : positions.Values.Max(point => point.X) + NodeWidth + Margin;
        var height = positions.Count == 0
            ? 0
            : positions.Values.Max(point => point.Y) + NodeHeight + Margin;
        return new ContentGraphLayout(positions, layers, width, height);
    }
}
