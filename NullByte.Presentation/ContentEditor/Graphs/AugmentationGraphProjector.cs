using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graphs;

public static class AugmentationGraphProjector
{
    public const string Section = "augmentations";

    public static ContentGraphProjection Project(ContentPackWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var root = ContentGraphJson.Root(workspace, Section);
        var augmentations = ContentGraphJson.Array(root, "augmentations");
        var nodes = new List<ContentGraphNode>();
        var nodesById = new Dictionary<string, ContentGraphNode>(StringComparer.Ordinal);
        var nodeByAugmentationId = new Dictionary<string, string>(StringComparer.Ordinal);
        var objectsByIndex = new Dictionary<int, ContentJsonObject>();

        if (augmentations is not null)
        {
            for (var index = 0; index < augmentations.Items.Count; index++)
            {
                if (augmentations.Items[index].Value is not ContentJsonObject augmentation)
                    continue;
                objectsByIndex[index] = augmentation;
                var id = ContentGraphJson.String(augmentation, "id") ?? string.Empty;
                var name = ContentGraphJson.String(augmentation, "name") ?? string.Empty;
                var nodeId = string.IsNullOrWhiteSpace(id) ? $"augmentation:#{index}" : NodeId(id);
                while (nodesById.ContainsKey(nodeId))
                    nodeId = $"{nodeId}@{index}";
                if (!string.IsNullOrWhiteSpace(id))
                    nodeByAugmentationId.TryAdd(id, nodeId);
                var label = !string.IsNullOrWhiteSpace(name) ? name : !string.IsNullOrWhiteSpace(id) ? id : $"Augmentation {index}";
                var node = new ContentGraphNode(
                    nodeId,
                    label,
                    BuildDetail(augmentation, id),
                    "AUGMENTATION",
                    "augmentations.augmentations",
                    string.IsNullOrWhiteSpace(id) ? null : id,
                    $"/augmentations/{index}");
                nodes.Add(node);
                nodesById[nodeId] = node;
            }
        }

        var edges = new List<ContentGraphEdge>();
        foreach (var (dependentIndex, augmentation) in objectsByIndex.OrderBy(pair => pair.Key))
        {
            if (augmentation.Get("prerequisites") is not ContentJsonArray prerequisites)
                continue;
            var dependentId = ContentGraphJson.String(augmentation, "id") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(dependentId))
                continue;
            var targetNodeId = nodeByAugmentationId[dependentId];
            for (var prerequisiteIndex = 0; prerequisiteIndex < prerequisites.Items.Count; prerequisiteIndex++)
            {
                if (prerequisites.Items[prerequisiteIndex].Value is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar)
                    continue;
                var prerequisiteId = scalar.StringValue ?? string.Empty;
                string sourceNodeId;
                var invalid = false;
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                {
                    sourceNodeId = $"missing:#{dependentIndex}-{prerequisiteIndex}";
                    invalid = true;
                    EnsurePlaceholder(sourceNodeId, "(empty prerequisite)");
                }
                else if (nodeByAugmentationId.TryGetValue(prerequisiteId, out var existing))
                {
                    sourceNodeId = existing;
                    invalid = string.Equals(prerequisiteId, dependentId, StringComparison.Ordinal);
                }
                else
                {
                    sourceNodeId = $"missing:{prerequisiteId}";
                    invalid = true;
                    EnsurePlaceholder(sourceNodeId, prerequisiteId);
                }

                edges.Add(new ContentGraphEdge(
                    $"prerequisite:{dependentIndex}:{prerequisiteIndex}",
                    sourceNodeId,
                    targetNodeId,
                    "requires",
                    "PREREQUISITE",
                    $"/augmentations/{dependentIndex}/prerequisites/{prerequisiteIndex}",
                    invalid));
            }
        }

        return new ContentGraphProjection(nodes, edges);

        void EnsurePlaceholder(string nodeId, string label)
        {
            if (nodesById.ContainsKey(nodeId))
                return;
            var placeholder = new ContentGraphNode(
                nodeId,
                label,
                "Missing augmentation reference",
                "MISSING",
                null,
                label.StartsWith("(", StringComparison.Ordinal) ? null : label,
                null,
                IsMissingReference: true,
                Badge: "MISSING");
            nodes.Add(placeholder);
            nodesById[nodeId] = placeholder;
        }
    }

    public static string NodeId(string augmentationId) => $"augmentation:{augmentationId}";

    private static string BuildDetail(ContentJsonObject augmentation, string id)
    {
        var parts = new List<string>();
        if (ContentGraphJson.RawString(augmentation, "basePrice") is { } price)
            parts.Add($"Price {price}");
        if (augmentation.Get("sellerFactionIds") is ContentJsonArray { Items.Count: > 0 } sellers)
            parts.Add($"{sellers.Items.Count} seller{(sellers.Items.Count == 1 ? string.Empty : "s")}");
        if (augmentation.Get("repeatable") is ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean, BooleanValue: true })
            parts.Add("Repeatable");
        if (parts.Count == 0 && !string.IsNullOrWhiteSpace(id))
            parts.Add(id);
        return string.Join(" · ", parts);
    }
}
