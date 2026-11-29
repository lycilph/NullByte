namespace NullByte.Core.Narrative.Dialogue;

/// <summary>
/// Immutable authored dialogue: the entries (topics and scenes) and the nodes they lead through.
/// The constructor rejects content that would break at runtime, such as a reply that points at a node
/// that does not exist or a node nothing can reach.
/// </summary>
public sealed partial class DialogueCatalog
{
    private readonly IReadOnlyDictionary<string, DialogueEntry> entriesById;
    private readonly IReadOnlyDictionary<string, DialogueNode> nodesById;
    private readonly IReadOnlyList<DialogueEntry> entries;

    public DialogueCatalog(IEnumerable<DialogueEntry> entries, IEnumerable<DialogueNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(nodes);

        var nodeMap = new Dictionary<string, DialogueNode>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            ArgumentNullException.ThrowIfNull(node);
            ArgumentException.ThrowIfNullOrWhiteSpace(node.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(node.Text);

            if (!nodeMap.TryAdd(node.Id, node))
                throw new ArgumentException($"Duplicate dialogue node ID '{node.Id}'.", nameof(nodes));

            var replyIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var reply in node.ReplyList)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(reply.Id);
                ArgumentException.ThrowIfNullOrWhiteSpace(reply.Text);

                if (!replyIds.Add(reply.Id))
                    throw new ArgumentException($"Dialogue node '{node.Id}' has more than one reply '{reply.Id}'.", nameof(nodes));
            }
        }

        var entryMap = new Dictionary<string, DialogueEntry>(StringComparer.Ordinal);
        var entryList = new List<DialogueEntry>();

        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Title);

            if (!entryMap.TryAdd(entry.Id, entry))
                throw new ArgumentException($"Duplicate dialogue entry ID '{entry.Id}'.", nameof(entries));

            if (!nodeMap.ContainsKey(entry.RootNodeId))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' starts at unknown node '{entry.RootNodeId}'.", nameof(entries));

            switch (entry.Kind)
            {
                case DialogueEntryKind.Scene when string.IsNullOrWhiteSpace(entry.PendingNotice):
                    throw new ArgumentException($"Dialogue scene '{entry.Id}' needs a pending notice.", nameof(entries));
                case DialogueEntryKind.Topic when entry.PendingNotice is not null:
                    throw new ArgumentException($"Dialogue topic '{entry.Id}' cannot have a pending notice.", nameof(entries));
                case not DialogueEntryKind.Scene and not DialogueEntryKind.Topic:
                    throw new ArgumentOutOfRangeException(nameof(entries), entry.Kind, "Unknown dialogue entry kind.");
            }

            entryList.Add(entry);
        }

        // Every pointer must land somewhere, and every node must be reachable from an entry.
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(entryList.Select(entry => entry.RootNodeId));

        while (pending.Count > 0)
        {
            var nodeId = pending.Pop();

            if (!reachable.Add(nodeId))
                continue;

            foreach (var reply in nodeMap[nodeId].ReplyList.Where(reply => reply.NextNodeId is not null))
            {
                if (!nodeMap.ContainsKey(reply.NextNodeId!))
                    throw new ArgumentException($"Reply '{reply.Id}' of node '{nodeId}' leads to unknown node '{reply.NextNodeId}'.", nameof(nodes));

                pending.Push(reply.NextNodeId!);
            }
        }

        var orphan = nodeMap.Keys.FirstOrDefault(id => !reachable.Contains(id));
        if (orphan is not null)
            throw new ArgumentException($"Dialogue node '{orphan}' cannot be reached from any entry.", nameof(nodes));

        foreach (var condition in entryList.SelectMany(entry => entry.RequirementList)
                     .Concat(nodeMap.Values.SelectMany(node => node.AdditionList).Select(addition => addition.When)))
        {
            Validate(condition, entryMap, nodeMap);
        }

        entriesById = entryMap;
        nodesById = nodeMap;
        this.entries = entryList;
    }

    /// <summary>Every entry, in the order the menu lists them.</summary>
    public IReadOnlyList<DialogueEntry> Entries => entries;

    /// <summary>Every node, in no particular order.</summary>
    public IReadOnlyCollection<DialogueNode> Nodes => nodesById.Values.ToArray();

    public DialogueEntry GetEntry(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return entriesById.TryGetValue(id, out var entry)
            ? entry
            : throw new KeyNotFoundException($"Dialogue entry '{id}' was not found.");
    }

    public DialogueNode GetNode(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return nodesById.TryGetValue(id, out var node)
            ? node
            : throw new KeyNotFoundException($"Dialogue node '{id}' was not found.");
    }

    // Milestones and discoveries live in the other catalog, so a test checks those; here only what this catalog owns.
    private static void Validate(
        DialogueCondition condition,
        IReadOnlyDictionary<string, DialogueEntry> entryMap,
        IReadOnlyDictionary<string, DialogueNode> nodeMap)
    {
        switch (condition)
        {
            case CompletedCondition completed when !entryMap.ContainsKey(completed.EntryId):
                throw new ArgumentException($"A dialogue condition refers to unknown entry '{completed.EntryId}'.");

            case ChoseCondition chose:
                if (!nodeMap.TryGetValue(chose.NodeId, out var node))
                    throw new ArgumentException($"A dialogue condition refers to unknown node '{chose.NodeId}'.");

                if (node.ReplyList.All(reply => reply.Id != chose.ReplyId))
                    throw new ArgumentException($"A dialogue condition refers to unknown reply '{chose.ReplyId}' of node '{chose.NodeId}'.");

                break;

            case AtLeastMilestonesCondition atLeast when atLeast.Count < 1 || atLeast.Count > atLeast.MilestoneIds.Count:
                throw new ArgumentException("An 'at least' dialogue condition needs a count between one and the number of milestones.");
        }
    }
}
