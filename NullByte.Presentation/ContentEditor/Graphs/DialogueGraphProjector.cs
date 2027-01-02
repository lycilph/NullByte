using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graphs;

public enum DialogueGraphLevel
{
    EntryGraph,
    ConversationTree
}

public sealed record DialogueConditionReference(
    string ReferencedEntryId,
    string? ReplyId,
    bool IsChoice,
    string LeafPath);

public static class DialogueGraphProjector
{
    public const string Section = "narrative.dialogues";

    public static ContentGraphProjection ProjectEntries(ContentPackWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var dialogues = GetDialogues(workspace);
        var nodes = new List<ContentGraphNode>();
        var nodesById = new Dictionary<string, ContentGraphNode>(StringComparer.Ordinal);
        var entries = new List<(int Index, ContentJsonObject Entry)>();
        var entryNodeIds = new List<string>();
        var nodeIdByEntryId = new Dictionary<string, string>(StringComparer.Ordinal);

        if (dialogues is not null)
        {
            for (var index = 0; index < dialogues.Items.Count; index++)
            {
                if (dialogues.Items[index].Value is not ContentJsonObject entry)
                    continue;
                var entryId = ContentGraphJson.String(entry, "id") ?? string.Empty;
                var title = ContentGraphJson.String(entry, "title") ?? string.Empty;
                var nodeId = string.IsNullOrWhiteSpace(entryId) ? $"entry:#{index}" : EntryNodeId(entryId);
                while (nodesById.ContainsKey(nodeId))
                    nodeId = $"{nodeId}@{index}";
                if (!string.IsNullOrWhiteSpace(entryId))
                    nodeIdByEntryId.TryAdd(entryId, nodeId);
                var label = !string.IsNullOrWhiteSpace(title) ? title : !string.IsNullOrWhiteSpace(entryId) ? entryId : $"Dialogue {index}";
                var meta = new List<string>();
                if (ContentGraphJson.String(entry, "kind") is { Length: > 0 } kind)
                    meta.Add(kind);
                if (ContentGraphJson.String(entry, "act") is { Length: > 0 } act)
                    meta.Add(act);
                if (ContentGraphJson.String(entry, "category") is { Length: > 0 } category)
                    meta.Add(category);
                var node = new ContentGraphNode(
                    nodeId,
                    label,
                    meta.Count > 0 ? string.Join(" · ", meta) : entryId,
                    "DIALOGUE",
                    "narrative.dialogues",
                    string.IsNullOrWhiteSpace(entryId) ? null : entryId,
                    $"/dialogues/{index}");
                nodes.Add(node);
                nodesById[nodeId] = node;
                entries.Add((index, entry));
                entryNodeIds.Add(nodeId);
            }
        }

        var edges = new List<ContentGraphEdge>();
        for (var entryPosition = 0; entryPosition < entries.Count; entryPosition++)
        {
            var (entryIndex, entry) = entries[entryPosition];
            var targetNodeId = entryNodeIds[entryPosition];
            var references = new List<DialogueConditionReference>();
            if (entry.Get("requirements") is ContentJsonObject requirements)
            {
                references.AddRange(EnumerateConditionReferences(
                    requirements,
                    $"/dialogues/{entryIndex}/requirements"));
            }
            if (entry.Get("nodes") is ContentJsonArray entryNodes)
            {
                for (var nodeIndex = 0; nodeIndex < entryNodes.Items.Count; nodeIndex++)
                {
                    if (entryNodes.Items[nodeIndex].Value is not ContentJsonObject nodeObject ||
                        nodeObject.Get("additions") is not ContentJsonArray additions)
                    {
                        continue;
                    }
                    for (var additionIndex = 0; additionIndex < additions.Items.Count; additionIndex++)
                    {
                        if (additions.Items[additionIndex].Value is not ContentJsonObject addition ||
                            addition.Get("condition") is not ContentJsonObject condition)
                        {
                            continue;
                        }
                        references.AddRange(EnumerateConditionReferences(
                            condition,
                            $"/dialogues/{entryIndex}/nodes/{nodeIndex}/additions/{additionIndex}/condition"));
                    }
                }
            }

            foreach (var reference in references)
            {
                var referencedEntryId = reference.ReferencedEntryId;
                var referencedEntry = FindEntryByReference(entries, referencedEntryId);
                var foundSourceNodeId = string.Empty;
                var found = !string.IsNullOrWhiteSpace(referencedEntryId) &&
                    nodeIdByEntryId.TryGetValue(referencedEntryId, out foundSourceNodeId);
                var missing = referencedEntry is null || !found;
                var sourceNodeId = missing
                    ? EnsureMissingNode(nodes, nodesById, referencedEntryId)
                    : foundSourceNodeId;
                var invalid = missing ||
                    (reference.IsChoice &&
                     (string.IsNullOrWhiteSpace(reference.ReplyId) ||
                      !EntryContainsReply(referencedEntry!, reference.ReplyId!)));
                var label = reference.IsChoice
                    ? $"choice: {reference.ReplyId ?? "?"}"
                    : "entry completed";
                edges.Add(new ContentGraphEdge(
                    $"condition:{reference.LeafPath}",
                    sourceNodeId!,
                    targetNodeId,
                    label,
                    reference.IsChoice ? "CHOICE" : "REQUIREMENT",
                    reference.LeafPath,
                    invalid));
            }
        }

        return new ContentGraphProjection(nodes, edges);
    }

    public static ContentGraphProjection ProjectConversation(ContentPackWorkspace workspace, string? entryId)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (string.IsNullOrWhiteSpace(entryId))
            return new ContentGraphProjection([], []);
        var dialogues = GetDialogues(workspace);
        if (dialogues is null)
            return new ContentGraphProjection([], []);
        var entryIndex = -1;
        ContentJsonObject? entry = null;
        for (var index = 0; index < dialogues.Items.Count; index++)
        {
            if (dialogues.Items[index].Value is ContentJsonObject candidate &&
                string.Equals(ContentGraphJson.String(candidate, "id"), entryId, StringComparison.Ordinal))
            {
                entryIndex = index;
                entry = candidate;
                break;
            }
        }
        if (entry is null || entry.Get("nodes") is not ContentJsonArray entryNodes)
            return new ContentGraphProjection([], []);

        var rootNodeId = ContentGraphJson.String(entry, "rootNodeId") ?? string.Empty;
        var nodes = new List<ContentGraphNode>();
        var nodesById = new Dictionary<string, ContentGraphNode>(StringComparer.Ordinal);
        var graphNodeIdByNodeId = new Dictionary<string, string>(StringComparer.Ordinal);
        var sourceNodeIds = new List<string>();

        for (var nodeIndex = 0; nodeIndex < entryNodes.Items.Count; nodeIndex++)
        {
            if (entryNodes.Items[nodeIndex].Value is not ContentJsonObject nodeObject)
            {
                sourceNodeIds.Add(string.Empty);
                continue;
            }
            var nodeId = ContentGraphJson.String(nodeObject, "id") ?? string.Empty;
            var graphNodeId = string.IsNullOrWhiteSpace(nodeId)
                ? $"node:#{nodeIndex}"
                : ConversationNodeId(nodeId);
            while (nodesById.ContainsKey(graphNodeId))
                graphNodeId = $"{graphNodeId}@{nodeIndex}";
            if (!string.IsNullOrWhiteSpace(nodeId))
                graphNodeIdByNodeId.TryAdd(nodeId, graphNodeId);
            var node = new ContentGraphNode(
                graphNodeId,
                string.IsNullOrWhiteSpace(nodeId) ? $"Node {nodeIndex}" : nodeId,
                BuildNodeDetail(nodeObject, nodeId),
                "NODE",
                "narrative.dialogues",
                null,
                $"/dialogues/{entryIndex}/nodes/{nodeIndex}",
                Badge: !string.IsNullOrWhiteSpace(nodeId) &&
                    string.Equals(nodeId, rootNodeId, StringComparison.Ordinal)
                        ? "ROOT"
                        : string.Empty);
            nodes.Add(node);
            nodesById[graphNodeId] = node;
            sourceNodeIds.Add(graphNodeId);
        }

        var edges = new List<ContentGraphEdge>();
        for (var nodeIndex = 0; nodeIndex < entryNodes.Items.Count; nodeIndex++)
        {
            if (entryNodes.Items[nodeIndex].Value is not ContentJsonObject nodeObject ||
                nodeObject.Get("replies") is not ContentJsonArray replies)
            {
                continue;
            }
            var sourceNodeId = sourceNodeIds[nodeIndex];
            if (string.IsNullOrEmpty(sourceNodeId))
                continue;
            for (var replyIndex = 0; replyIndex < replies.Items.Count; replyIndex++)
            {
                if (replies.Items[replyIndex].Value is not ContentJsonObject reply)
                    continue;
                var nextNodeId = ContentGraphJson.String(reply, "nextNodeId");
                if (string.IsNullOrWhiteSpace(nextNodeId))
                    continue;
                var missing = !graphNodeIdByNodeId.TryGetValue(nextNodeId, out var targetNodeId);
                if (missing)
                    targetNodeId = EnsureMissingNode(nodes, nodesById, nextNodeId);
                var replyLabel = ReplyLabel(reply);
                edges.Add(new ContentGraphEdge(
                    $"reply:{entryIndex}:{nodeIndex}:{replyIndex}",
                    sourceNodeId,
                    targetNodeId!,
                    replyLabel,
                    "REPLY",
                    $"/dialogues/{entryIndex}/nodes/{nodeIndex}/replies/{replyIndex}",
                    missing));
            }
        }

        return new ContentGraphProjection(nodes, edges);
    }

    public static (int Index, ContentJsonObject Entry)? FindEntry(ContentPackWorkspace workspace, string entryId)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var dialogues = GetDialogues(workspace);
        if (dialogues is null)
            return null;
        for (var index = 0; index < dialogues.Items.Count; index++)
        {
            if (dialogues.Items[index].Value is ContentJsonObject entry &&
                string.Equals(ContentGraphJson.String(entry, "id"), entryId, StringComparison.Ordinal))
            {
                return (index, entry);
            }
        }
        return null;
    }

    public static IReadOnlyList<DialogueConditionReference> EnumerateConditionReferences(
        ContentJsonObject condition,
        string conditionPath)
    {
        var references = new List<DialogueConditionReference>();
        Enumerate(condition, conditionPath, references);
        return references;
    }

    public static string EntryNodeId(string entryId) => $"entry:{entryId}";

    public static string ConversationNodeId(string nodeId) => $"node:{nodeId}";

    private static void Enumerate(
        ContentJsonObject condition,
        string conditionPath,
        List<DialogueConditionReference> references)
    {
        var type = ContentGraphJson.String(condition, "type") ?? string.Empty;
        if (string.Equals(type, "dialogueEntryCompleted", StringComparison.OrdinalIgnoreCase))
        {
            references.Add(new DialogueConditionReference(
                ContentGraphJson.String(condition, "entryId") ?? string.Empty,
                null,
                false,
                conditionPath));
            return;
        }
        if (string.Equals(type, "dialogueChoiceRecorded", StringComparison.OrdinalIgnoreCase))
        {
            references.Add(new DialogueConditionReference(
                ContentGraphJson.String(condition, "entryId") ?? string.Empty,
                ContentGraphJson.String(condition, "replyId"),
                true,
                conditionPath));
            return;
        }
        if (string.Equals(type, "allOf", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(type, "anyOf", StringComparison.OrdinalIgnoreCase))
        {
            if (condition.Get("conditions") is ContentJsonArray conditions)
            {
                for (var index = 0; index < conditions.Items.Count; index++)
                {
                    if (conditions.Items[index].Value is ContentJsonObject child)
                        Enumerate(child, $"{conditionPath}/conditions/{index}", references);
                }
            }
            return;
        }
        if (string.Equals(type, "not", StringComparison.OrdinalIgnoreCase) &&
            condition.Get("condition") is ContentJsonObject inner)
        {
            Enumerate(inner, $"{conditionPath}/condition", references);
        }
    }

    private static ContentJsonArray? GetDialogues(ContentPackWorkspace workspace) =>
        ContentGraphJson.Array(ContentGraphJson.Root(workspace, Section), "dialogues");

    private static string EnsureMissingNode(
        List<ContentGraphNode> nodes,
        Dictionary<string, ContentGraphNode> nodesById,
        string? missingId)
    {
        var key = string.IsNullOrWhiteSpace(missingId)
            ? "missing:#empty"
            : $"missing:{missingId}";
        if (nodesById.ContainsKey(key))
            return key;
        var node = new ContentGraphNode(
            key,
            string.IsNullOrWhiteSpace(missingId) ? "(missing entry)" : missingId,
            "Missing dialogue reference",
            "MISSING",
            "narrative.dialogues",
            string.IsNullOrWhiteSpace(missingId) ? null : missingId,
            null,
            IsMissingReference: true,
            Badge: "MISSING");
        nodes.Add(node);
        nodesById[key] = node;
        return key;
    }

    private static ContentJsonObject? FindEntryByReference(
        List<(int Index, ContentJsonObject Entry)> entries,
        string? entryId) =>
        entries
            .Select(item => item.Entry)
            .FirstOrDefault(entry =>
                string.Equals(ContentGraphJson.String(entry, "id"), entryId, StringComparison.Ordinal));

    private static bool EntryContainsReply(ContentJsonObject entry, string replyId)
    {
        if (entry.Get("nodes") is not ContentJsonArray nodes)
            return false;
        foreach (var nodeItem in nodes.Items)
        {
            if (nodeItem.Value is not ContentJsonObject node ||
                node.Get("replies") is not ContentJsonArray replies)
            {
                continue;
            }
            foreach (var replyItem in replies.Items)
            {
                if (replyItem.Value is ContentJsonObject reply &&
                    string.Equals(ContentGraphJson.String(reply, "id"), replyId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string BuildNodeDetail(ContentJsonObject node, string nodeId)
    {
        var parts = new List<string>();
        var text = ContentGraphJson.String(node, "text") ?? string.Empty;
        var firstLine = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        if (!string.IsNullOrEmpty(firstLine))
        {
            parts.Add(firstLine.Length > 72 ? firstLine[..72] + "…" : firstLine);
        }
        if (node.Get("additions") is ContentJsonArray { Items.Count: > 0 } additions)
            parts.Add($"+{additions.Items.Count} addition{(additions.Items.Count == 1 ? string.Empty : "s")}");
        if (parts.Count == 0 && !string.IsNullOrWhiteSpace(nodeId))
            parts.Add(nodeId);
        return string.Join(" · ", parts);
    }

    private static string ReplyLabel(ContentJsonObject reply)
    {
        var text = ContentGraphJson.String(reply, "text") ?? string.Empty;
        var firstLine = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        if (!string.IsNullOrEmpty(firstLine))
            return firstLine.Length > 48 ? firstLine[..48] + "…" : firstLine;
        return ContentGraphJson.String(reply, "id") ?? "(reply)";
    }
}
