namespace NullByte.Presentation.ContentEditor.Graph;

public sealed record UnlockGraphLayout(
    IReadOnlyDictionary<string, UnlockGraphPoint> Positions,
    IReadOnlyDictionary<string, int> Layers,
    double Width,
    double Height);

/// <summary>
/// Deterministic left-to-right layered layout for unlock graphs. Cycles are collapsed into
/// strongly connected components for layering while individual nodes in a cycle remain visible.
/// </summary>
public static class UnlockGraphLayoutEngine
{
    public const double NodeWidth = 236;
    public const double NodeHeight = 82;
    public const double LayerSpacing = 300;
    public const double RowPitch = 108;
    public const double OriginX = 72;
    public const double OriginY = 64;
    public const double Margin = 64;

    public static UnlockGraphLayout Compute(UnlockGraphProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        if (projection.Nodes.Count == 0)
            return new UnlockGraphLayout(
                new Dictionary<string, UnlockGraphPoint>(StringComparer.Ordinal),
                new Dictionary<string, int>(StringComparer.Ordinal),
                0,
                0);

        var nodesById = projection.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var nodeIds = projection.Nodes.Select(node => node.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var edges = projection.Edges
            .Where(edge => nodesById.ContainsKey(edge.SourceId) && nodesById.ContainsKey(edge.TargetId))
            .OrderBy(edge => edge.Id, StringComparer.Ordinal)
            .ToArray();

        var components = StronglyConnectedComponents(nodeIds, edges);
        var componentByNode = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
        {
            foreach (var nodeId in components[componentIndex])
                componentByNode[nodeId] = componentIndex;
        }

        var componentBaseLayers = new int[components.Count];
        var componentIds = new string[components.Count];
        for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
        {
            var members = components[componentIndex];
            componentBaseLayers[componentIndex] = members.Max(nodeId => BaseLayer(nodesById[nodeId].Kind));
            componentIds[componentIndex] = members
                .OrderBy(member => member, StringComparer.Ordinal)
                .First();
        }

        var outgoing = new HashSet<int>[components.Count];
        var incomingCount = new int[components.Count];
        for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
            outgoing[componentIndex] = [];
        foreach (var edge in edges)
        {
            var source = componentByNode[edge.SourceId];
            var target = componentByNode[edge.TargetId];
            if (source != target && outgoing[source].Add(target))
                incomingCount[target]++;
        }

        var layers = new int[components.Count];
        Array.Copy(componentBaseLayers, layers, components.Count);
        var ready = new SortedSet<(string Key, int Component)>(
            comparer: Comparer<(string Key, int Component)>.Create((left, right) =>
            {
                var byKey = string.Compare(left.Key, right.Key, StringComparison.Ordinal);
                return byKey != 0 ? byKey : left.Component.CompareTo(right.Component);
            }));
        for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
        {
            if (incomingCount[componentIndex] == 0)
                ready.Add((componentIds[componentIndex], componentIndex));
        }

        while (ready.Count > 0)
        {
            var current = ready.Min;
            ready.Remove(current);
            foreach (var target in outgoing[current.Component].OrderBy(id => componentIds[id], StringComparer.Ordinal))
            {
                layers[target] = Math.Max(
                    layers[target],
                    Math.Max(componentBaseLayers[target], layers[current.Component] + 1));
                incomingCount[target]--;
                if (incomingCount[target] == 0)
                    ready.Add((componentIds[target], target));
            }
        }

        var nodeLayers = nodeIds.ToDictionary(
            id => id,
            id => layers[componentByNode[id]],
            StringComparer.Ordinal);
        var layerGroups = nodeIds
            .GroupBy(id => nodeLayers[id])
            .OrderBy(group => group.Key)
            .Select(group => group
                .OrderBy(id => KindOrder(nodesById[id].Kind))
                .ThenBy(id => id, StringComparer.Ordinal)
                .ToArray())
            .ToArray();

        var maxLayerCount = layerGroups.Length == 0 ? 0 : layerGroups.Max(group => group.Length);
        var positions = new Dictionary<string, UnlockGraphPoint>(StringComparer.Ordinal);
        var layerIndex = 0;
        foreach (var group in layerGroups)
        {
            var startY = OriginY + (maxLayerCount - group.Length) * RowPitch / 2d;
            for (var index = 0; index < group.Length; index++)
            {
                positions[group[index]] = new UnlockGraphPoint(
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
        return new UnlockGraphLayout(positions, nodeLayers, width, height);
    }

    private static int BaseLayer(UnlockGraphNodeKind kind) => kind switch
    {
        UnlockGraphNodeKind.Initial => 0,
        UnlockGraphNodeKind.Rule => 0,
        UnlockGraphNodeKind.Milestone => 0,
        UnlockGraphNodeKind.Program => 0,
        UnlockGraphNodeKind.Hardware => 0,
        UnlockGraphNodeKind.Unlock => 1,
        UnlockGraphNodeKind.MissingReference => 1,
        UnlockGraphNodeKind.JournalGuide => 2,
        UnlockGraphNodeKind.Condition => 2,
        _ => 2
    };

    private static int KindOrder(UnlockGraphNodeKind kind) => kind switch
    {
        UnlockGraphNodeKind.Initial => 0,
        UnlockGraphNodeKind.Rule => 1,
        UnlockGraphNodeKind.Milestone => 2,
        UnlockGraphNodeKind.Program => 3,
        UnlockGraphNodeKind.Hardware => 4,
        UnlockGraphNodeKind.Unlock => 5,
        UnlockGraphNodeKind.MissingReference => 6,
        UnlockGraphNodeKind.JournalGuide => 7,
        UnlockGraphNodeKind.Condition => 8,
        _ => 9
    };

    private static List<List<string>> StronglyConnectedComponents(
        IReadOnlyList<string> nodeIds,
        IReadOnlyList<UnlockGraphEdge> edges)
    {
        var adjacency = nodeIds.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var edge in edges)
            adjacency[edge.SourceId].Add(edge.TargetId);

        var index = 0;
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowLinks = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var components = new List<List<string>>();

        void Visit(string id)
        {
            indices[id] = index;
            lowLinks[id] = index;
            index++;
            stack.Push(id);
            onStack.Add(id);

            foreach (var target in adjacency[id])
            {
                if (!indices.ContainsKey(target))
                {
                    Visit(target);
                    lowLinks[id] = Math.Min(lowLinks[id], lowLinks[target]);
                }
                else if (onStack.Contains(target))
                {
                    lowLinks[id] = Math.Min(lowLinks[id], indices[target]);
                }
            }

            if (lowLinks[id] != indices[id])
                return;

            var component = new List<string>();
            string current;
            do
            {
                current = stack.Pop();
                onStack.Remove(current);
                component.Add(current);
            } while (!string.Equals(current, id, StringComparison.Ordinal));
            components.Add(component);
        }

        foreach (var id in nodeIds)
        {
            if (!indices.ContainsKey(id))
                Visit(id);
        }
        return components;
    }
}
