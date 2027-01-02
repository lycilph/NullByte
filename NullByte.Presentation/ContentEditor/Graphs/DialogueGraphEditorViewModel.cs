using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed partial class DialogueGraphEditorViewModel : ContentGraphEditorViewModel
{
    private readonly ContentTypeRegistration registration;
    private DialogueGraphLevel level = DialogueGraphLevel.EntryGraph;
    private string? conversationEntryId;
    private string? conversationTitle;
    private string? lastEntrySelectionId;

    public DialogueGraphEditorViewModel(
        ContentPackWorkspace workspace,
        ContentTypeRegistration registration,
        Action onChanged,
        IDialogService? dialogs)
        : base(workspace, onChanged, dialogs)
    {
        ArgumentNullException.ThrowIfNull(registration);
        this.registration = registration;
    }

    public DialogueGraphLevel Level => level;

    public bool IsEntryLevel => level == DialogueGraphLevel.EntryGraph;

    public bool IsTreeLevel => level == DialogueGraphLevel.ConversationTree;

    public bool CanGoBack => IsTreeLevel;

    public string LevelTitle => IsTreeLevel
        ? $"Conversation: {conversationTitle ?? conversationEntryId}"
        : "Dialogues";

    public string BreadcrumbText => IsTreeLevel
        ? $"Dialogues / {conversationTitle ?? conversationEntryId}"
        : "Dialogues";

    protected override ContentGraphProjection BuildProjection() =>
        level == DialogueGraphLevel.EntryGraph
            ? DialogueGraphProjector.ProjectEntries(Workspace)
            : DialogueGraphProjector.ProjectConversation(Workspace, conversationEntryId);

    protected override ContentJsonNode? ResolveInspectorNode(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        edge is not null
            ? ContentGraphJson.ResolveObject(Workspace, DialogueGraphProjector.Section, edge.JsonPath)
            : node is not null
                ? ContentGraphJson.ResolveObject(Workspace, DialogueGraphProjector.Section, node.JsonPath)
                : null;

    protected override ContentJsonNode? ResolveInspectorNode(ContentGraphAttachmentViewModel attachment) =>
        ContentGraphJson.ResolveObject(Workspace, DialogueGraphProjector.Section, attachment.Id);

    protected override ContentJsonSchema? ResolveInspectorSchema(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        level == DialogueGraphLevel.EntryGraph && node is not null
            ? ContentJsonSchemaCatalog.GetDefinitionSchema(DialogueGraphProjector.Section, "/dialogues")
            : null;

    protected override string BuildInspectorTitle(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        edge is not null
            ? (level == DialogueGraphLevel.EntryGraph ? "CONDITION" : "REPLY")
            : node is not null
                ? (level == DialogueGraphLevel.EntryGraph ? "DIALOGUE" : "NODE")
                : "SELECTION";

    protected override string BuildInspectorTitle(ContentGraphAttachmentViewModel attachment) => "REPLY";

    protected override string BuildInspectorIdentity(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        edge is not null
            ? $"{edge.SourceNode.Label} -> {edge.TargetNode.Label} ({edge.Label})"
            : node?.Label ?? string.Empty;

    protected override string BuildInspectorIdentity(ContentGraphAttachmentViewModel attachment) => attachment.Label;

    protected override string BuildCountsText(ContentGraphProjection projection)
    {
        if (level == DialogueGraphLevel.EntryGraph)
            return $"{projection.Nodes.Count} dialogue entries · {projection.Edges.Count} references";
        var terminalCount = Nodes.Sum(node => node.Attachments.Count);
        return $"{projection.Nodes.Count} nodes · {projection.Edges.Count + terminalCount} replies";
    }

    protected override bool CanDeleteSelection() =>
        SelectedNode is not null || SelectedEdge is not null || SelectedAttachment is not null;

    protected override void OnSelectionUpdated()
    {
        DuplicateNodeCommand.NotifyCanExecuteChanged();
        SetAsRootCommand.NotifyCanExecuteChanged();
        BackToEntryGraphCommand.NotifyCanExecuteChanged();
    }

    protected override void OnRefreshCompleted() => NotifyLevelChanged();

    protected override void DecorateNodes(IReadOnlyDictionary<string, ContentGraphNodeViewModel> nodes)
    {
        foreach (var node in nodes.Values)
        {
            node.Attachments.Clear();
            if (level != DialogueGraphLevel.ConversationTree || node.IsMissingReference || node.JsonPath is null)
                continue;
            var nodeObject = ResolveObject(node.JsonPath);
            if (nodeObject?.Get("replies") is not ContentJsonArray replies)
                continue;
            for (var replyIndex = 0; replyIndex < replies.Items.Count; replyIndex++)
            {
                if (replies.Items[replyIndex].Value is not ContentJsonObject reply ||
                    !string.IsNullOrWhiteSpace(ContentGraphJson.String(reply, "nextNodeId")))
                {
                    continue;
                }
                var replyId = ContentGraphJson.String(reply, "id") ?? $"reply-{replyIndex}";
                var text = ContentGraphJson.String(reply, "text");
                var label = !string.IsNullOrWhiteSpace(text)
                    ? FirstLine(text, 40)
                    : replyId;
                node.Attachments.Add(new ContentGraphAttachmentViewModel(
                    $"{node.JsonPath}/replies/{replyIndex}",
                    label,
                    "REPLY",
                    node.Id));
            }
        }
    }

    [RelayCommand]
    public void OpenConversation(ContentGraphNodeViewModel? node)
    {
        if (level != DialogueGraphLevel.EntryGraph)
            return;
        var target = node ?? SelectedNode;
        if (target is null || target.IsMissingReference || string.IsNullOrWhiteSpace(target.DefinitionId))
            return;
        OpenConversationEntry(target.DefinitionId, target.Id);
    }

    private void OpenConversationEntry(string entryId, string entryNodeId)
    {
        var found = DialogueGraphProjector.FindEntry(Workspace, entryId);
        if (found is null)
            return;
        lastEntrySelectionId = entryNodeId;
        conversationEntryId = entryId;
        conversationTitle = ContentGraphJson.String(found.Value.Entry, "title") is { Length: > 0 } title
            ? title
            : entryId;
        level = DialogueGraphLevel.ConversationTree;
        var rootNodeId = ContentGraphJson.String(found.Value.Entry, "rootNodeId");
        SetPendingSelection(
            string.IsNullOrWhiteSpace(rootNodeId)
                ? null
                : DialogueGraphProjector.ConversationNodeId(rootNodeId),
            null);
        StatusMessage = string.Empty;
        NotifyLevelChanged();
        RefreshFromCurrentDiagnostics();
    }

    [RelayCommand(CanExecute = nameof(CanNavigateBack))]
    public void BackToEntryGraph()
    {
        if (level != DialogueGraphLevel.ConversationTree)
            return;
        level = DialogueGraphLevel.EntryGraph;
        conversationEntryId = null;
        conversationTitle = null;
        var previous = lastEntrySelectionId;
        lastEntrySelectionId = null;
        SetPendingSelection(previous, null);
        StatusMessage = string.Empty;
        NotifyLevelChanged();
        RefreshFromCurrentDiagnostics();
    }

    private bool CanNavigateBack() => IsTreeLevel;

    [RelayCommand]
    public void CreateNode()
    {
        if (level != DialogueGraphLevel.EntryGraph)
        {
            StatusMessage = "Drag from a reply handle onto empty canvas to create a new node.";
            return;
        }
        var dialogues = GetDialogues();
        if (dialogues is null)
        {
            StatusMessage = "The dialogue document is not available.";
            return;
        }
        var identity = ContentNodeFactory.NextUniqueId(dialogues, registration, "new");
        var schema = ContentJsonSchemaCatalog.GetDefinitionSchema(DialogueGraphProjector.Section, "/dialogues");
        var entry = ContentNodeFactory.CreateDefinitionNode(registration, identity, schema);
        entry.Set("id", ContentJsonScalar.FromString(identity));
        var rootNodeId = $"{identity}.root";
        var rootNode = new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString(rootNodeId))
            .Set("text", ContentJsonScalar.FromString("New dialogue node"))
            .Set("replies", new ContentJsonArray())
            .Set("additions", new ContentJsonArray());
        var nodes = new ContentJsonArray();
        nodes.Add(rootNode);
        entry.Set("rootNodeId", ContentJsonScalar.FromString(rootNodeId));
        entry.Set("nodes", nodes);
        dialogues.Add(entry);
        StatusMessage = string.Empty;
        SetPendingSelection(DialogueGraphProjector.EntryNodeId(identity), null);
        CommitChange();
    }

    private bool CanDuplicateNode() =>
        level == DialogueGraphLevel.EntryGraph &&
        SelectedNode is not null &&
        !SelectedNode.IsMissingReference;

    [RelayCommand(CanExecute = nameof(CanDuplicateNode))]
    public void DuplicateNode()
    {
        if (level != DialogueGraphLevel.EntryGraph || SelectedNode is null)
            return;
        var dialogues = GetDialogues();
        if (dialogues is null)
            return;
        var source = SelectedNode.JsonPath is null ? null : ResolveObject(SelectedNode.JsonPath);
        if (source is null)
            return;
        var sourceIndex = FindItemIndex(dialogues, source);
        if (sourceIndex < 0)
            return;
        var existingId = ContentGraphJson.String(source, "id") ?? string.Empty;
        var newId = ContentNodeFactory.NextUniqueId(
            dialogues,
            registration,
            existingId.Length == 0 ? "copy" : $"{existingId}-copy");
        var clone = source.Clone();
        clone.Set("id", ContentJsonScalar.FromString(newId));
        dialogues.Insert(sourceIndex + 1, clone);
        StatusMessage = string.Empty;
        SetPendingSelection(DialogueGraphProjector.EntryNodeId(newId), null);
        CommitChange();
    }

    private bool CanSetAsRoot() =>
        level == DialogueGraphLevel.ConversationTree &&
        SelectedNode is not null &&
        !SelectedNode.IsMissingReference;

    [RelayCommand(CanExecute = nameof(CanSetAsRoot))]
    public void SetAsRoot()
    {
        if (level != DialogueGraphLevel.ConversationTree || SelectedNode is null)
            return;
        var entry = GetConversationEntry();
        var nodeObject = SelectedNode.JsonPath is null ? null : ResolveObject(SelectedNode.JsonPath);
        if (entry is null || nodeObject is null)
            return;
        var nodeId = ContentGraphJson.String(nodeObject, "id");
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            StatusMessage = "The selected node has no id.";
            return;
        }
        entry.Set("rootNodeId", ContentJsonScalar.FromString(nodeId));
        StatusMessage = string.Empty;
        SetPendingSelection(SelectedNode.Id, null);
        CommitChange();
    }

    protected override bool TryConnect(string sourceNodeId, string targetNodeId) =>
        level == DialogueGraphLevel.EntryGraph
            ? TryConnectEntries(sourceNodeId, targetNodeId)
            : TryConnectTree(sourceNodeId, targetNodeId);

    protected override bool TryConnectToNewNode(string sourceNodeId, ContentGraphPoint dropPoint) =>
        level == DialogueGraphLevel.ConversationTree && TryCreateNodeFromReply(sourceNodeId, dropPoint);

    private bool TryConnectEntries(string sourceNodeId, string targetNodeId)
    {
        var source = Nodes.FirstOrDefault(node => string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal));
        var target = Nodes.FirstOrDefault(node => string.Equals(node.Id, targetNodeId, StringComparison.Ordinal));
        if (source is null || target is null ||
            source.IsMissingReference || target.IsMissingReference ||
            string.IsNullOrWhiteSpace(source.DefinitionId) || string.IsNullOrWhiteSpace(target.DefinitionId))
        {
            StatusMessage = "Both entries must be existing dialogue entries.";
            return false;
        }
        if (string.Equals(source.DefinitionId, target.DefinitionId, StringComparison.Ordinal))
        {
            StatusMessage = "A dialogue entry cannot require itself.";
            return false;
        }
        var targetObject = target.JsonPath is null ? null : ResolveObject(target.JsonPath);
        if (targetObject is null)
            return false;
        var existing = targetObject.Get("requirements") as ContentJsonObject;
        if (existing is not null &&
            DialogueGraphProjector.EnumerateConditionReferences(existing, "/requirements")
                .Any(reference => !reference.IsChoice &&
                    string.Equals(reference.ReferencedEntryId, source.DefinitionId, StringComparison.Ordinal)))
        {
            StatusMessage = "That requirement already exists.";
            return false;
        }
        var newCondition = new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("dialogueEntryCompleted"))
            .Set("entryId", ContentJsonScalar.FromString(source.DefinitionId));
        if (existing is null)
        {
            targetObject.Set("requirements", newCondition);
        }
        else if (string.Equals(ContentGraphJson.String(existing, "type"), "allOf", StringComparison.OrdinalIgnoreCase))
        {
            if (existing.Get("conditions") is ContentJsonArray conditions)
            {
                conditions.Add(newCondition);
            }
            else
            {
                var created = new ContentJsonArray();
                created.Add(newCondition);
                existing.Set("conditions", created);
            }
        }
        else
        {
            var allOf = new ContentJsonObject()
                .Set("type", ContentJsonScalar.FromString("allOf"))
                .Set("conditions", new ContentJsonArray().Add(existing).Add(newCondition));
            targetObject.Set("requirements", allOf);
        }
        StatusMessage = string.Empty;
        SetPendingSelection(target.Id, null);
        return true;
    }

    private bool TryConnectTree(string sourceNodeId, string targetNodeId)
    {
        var source = Nodes.FirstOrDefault(node => string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal));
        var target = Nodes.FirstOrDefault(node => string.Equals(node.Id, targetNodeId, StringComparison.Ordinal));
        if (source is null || target is null || source.IsMissingReference || target.IsMissingReference)
        {
            StatusMessage = "Both ends of a reply must be existing nodes.";
            return false;
        }
        var entry = GetConversationEntry();
        var entryIndex = GetConversationEntryIndex();
        var hasSourcePath = ParseNodePath(source.JsonPath, out var parsedEntryIndex, out var sourceNodeIndex);
        var sourceNode = source.JsonPath is null ? null : ResolveObject(source.JsonPath);
        var targetNode = target.JsonPath is null ? null : ResolveObject(target.JsonPath);
        if (entry is null || entryIndex < 0 || !hasSourcePath || parsedEntryIndex != entryIndex ||
            sourceNode is null || targetNode is null)
        {
            return false;
        }
        var targetNodeKeyId = ContentGraphJson.String(targetNode, "id");
        if (string.IsNullOrWhiteSpace(targetNodeKeyId))
        {
            StatusMessage = "The target node has no id.";
            return false;
        }
        var replies = sourceNode.Get("replies") as ContentJsonArray;
        if (replies is null)
        {
            replies = new ContentJsonArray();
            sourceNode.Set("replies", replies);
        }
        var replyId = NextUniqueReplyId(entry);
        replies.Add(new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString(replyId))
            .Set("text", ContentJsonScalar.FromString("New reply"))
            .Set("nextNodeId", ContentJsonScalar.FromString(targetNodeKeyId)));
        StatusMessage = string.Empty;
        SetPendingSelection(null, $"reply:{entryIndex}:{sourceNodeIndex}:{replies.Items.Count - 1}");
        return true;
    }

    private bool TryCreateNodeFromReply(string sourceNodeId, ContentGraphPoint dropPoint)
    {
        var source = Nodes.FirstOrDefault(node => string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal));
        if (source is null || source.IsMissingReference)
            return false;
        var entry = GetConversationEntry();
        var entryIndex = GetConversationEntryIndex();
        var hasSourcePath = ParseNodePath(source.JsonPath, out var parsedEntryIndex, out _);
        var sourceNode = source.JsonPath is null ? null : ResolveObject(source.JsonPath);
        if (entry is null || entryIndex < 0 || !hasSourcePath || parsedEntryIndex != entryIndex || sourceNode is null)
            return false;
        var nodes = entry.Get("nodes") as ContentJsonArray;
        if (nodes is null)
        {
            nodes = new ContentJsonArray();
            entry.Set("nodes", nodes);
        }
        var entryId = conversationEntryId ?? ContentGraphJson.String(entry, "id") ?? string.Empty;
        var nodeId = NextUniqueNodeId(entry, entryId);
        var newNode = new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString(nodeId))
            .Set("text", ContentJsonScalar.FromString("New node"))
            .Set("replies", new ContentJsonArray())
            .Set("additions", new ContentJsonArray());
        nodes.Add(newNode);
        var replies = sourceNode.Get("replies") as ContentJsonArray;
        if (replies is null)
        {
            replies = new ContentJsonArray();
            sourceNode.Set("replies", replies);
        }
        var replyId = NextUniqueReplyId(entry);
        replies.Add(new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString(replyId))
            .Set("text", ContentJsonScalar.FromString("New reply"))
            .Set("nextNodeId", ContentJsonScalar.FromString(nodeId)));
        SetSessionPosition(DialogueGraphProjector.ConversationNodeId(nodeId), dropPoint);
        StatusMessage = string.Empty;
        SetPendingSelection(DialogueGraphProjector.ConversationNodeId(nodeId), null);
        return true;
    }

    protected override async Task DeleteSelectionCoreAsync()
    {
        if (SelectedAttachment is not null)
        {
            if (ParseReplyPath(SelectedAttachment.Id, out var entryIndex, out var nodeIndex, out var replyIndex))
                await DeleteReplyAsync(entryIndex, nodeIndex, replyIndex);
            return;
        }
        if (SelectedEdge is not null)
        {
            if (level == DialogueGraphLevel.EntryGraph)
                await DeleteEntryEdgeAsync(SelectedEdge);
            else if (ParseReplyPath(SelectedEdge.JsonPath, out var entryIndex, out var nodeIndex, out var replyIndex))
                await DeleteReplyAsync(entryIndex, nodeIndex, replyIndex);
            return;
        }
        if (SelectedNode is null)
            return;
        if (level == DialogueGraphLevel.EntryGraph)
        {
            var entryIndex = ParseEntryIndex(SelectedNode.JsonPath);
            var dialogues = GetDialogues();
            if (entryIndex >= 0 && dialogues is not null && entryIndex < dialogues.Items.Count)
                await DeleteEntryAsync(entryIndex);
            return;
        }
        if (ParseNodePath(SelectedNode.JsonPath, out var treeEntryIndex, out var treeNodeIndex))
            await DeleteTreeNodeAsync(treeEntryIndex, treeNodeIndex);
    }

    private async Task DeleteEntryEdgeAsync(ContentGraphEdgeViewModel edge)
    {
        if (string.IsNullOrWhiteSpace(edge.JsonPath))
        {
            StatusMessage = "The dialogue reference could not be found.";
            return;
        }
        var tokens = DialogueReferenceCleanup.ParseTokens(edge.JsonPath);
        if (tokens.Contains("additions", StringComparer.Ordinal))
        {
            if (!DialogueReferenceCleanup.TryRemoveAdditionCondition(
                Workspace,
                edge.JsonPath,
                out var additionDescription,
                out var removeAddition))
            {
                StatusMessage = "The dialogue reference could not be found.";
                return;
            }
            var additional = additionDescription is null ? [] : new[] { additionDescription };
            var additionPlan = new CascadePlan(
                "Remove dialogue reference",
                $"Reference '{edge.SourceNode.Label}' -> '{edge.TargetNode.Label}' will be removed.",
                additional,
                () =>
                {
                    removeAddition?.Invoke();
                    SetPendingSelection(null, null);
                });
            StatusMessage = string.Empty;
            await ConfirmAndApplyAsync(additionPlan);
            return;
        }

        if (!DialogueReferenceCleanup.TryRemoveRequirementCondition(Workspace, edge.JsonPath, out var removeCondition))
        {
            StatusMessage = "The dialogue reference could not be found.";
            return;
        }
        var plan = new CascadePlan(
            "Remove dialogue requirement",
            $"Requirement from '{edge.SourceNode.Label}' on '{edge.TargetNode.Label}' will be removed.",
            [],
            () =>
            {
                removeCondition?.Invoke();
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private async Task DeleteEntryAsync(int entryIndex)
    {
        var dialogues = GetDialogues();
        if (dialogues is null || entryIndex < 0 || entryIndex >= dialogues.Items.Count ||
            dialogues.Items[entryIndex].Value is not ContentJsonObject entry)
        {
            StatusMessage = "The dialogue entry could not be found.";
            return;
        }
        var entryId = ContentGraphJson.String(entry, "id") ?? string.Empty;
        var title = ContentGraphJson.String(entry, "title") is { Length: > 0 } entryTitle
            ? entryTitle
            : entryId;
        var cleanup = string.IsNullOrWhiteSpace(entryId)
            ? new DialogueCleanupPlan([], [])
            : DialogueReferenceCleanup.PlanEntryRemoval(Workspace, entryId, entry);
        var plan = new CascadePlan(
            "Delete dialogue entry",
            $"Dialogue entry '{title}' ({entryId}) will be removed.",
            cleanup.Descriptions,
            () =>
            {
                ContentGraphJson.RemoveReference(dialogues, entry);
                cleanup.Apply();
                SetPendingSelection(null, null);
                if (level == DialogueGraphLevel.ConversationTree)
                {
                    level = DialogueGraphLevel.EntryGraph;
                    conversationEntryId = null;
                    conversationTitle = null;
                    lastEntrySelectionId = null;
                    NotifyLevelChanged();
                }
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private async Task DeleteReplyAsync(int entryIndex, int nodeIndex, int replyIndex)
    {
        var entry = FindDialogueEntryAt(entryIndex);
        var nodes = entry?.Get("nodes") as ContentJsonArray;
        if (entry is null || nodes is null || nodeIndex < 0 || nodeIndex >= nodes.Items.Count ||
            nodes.Items[nodeIndex].Value is not ContentJsonObject node ||
            node.Get("replies") is not ContentJsonArray replies ||
            replyIndex < 0 || replyIndex >= replies.Items.Count ||
            replies.Items[replyIndex].Value is not ContentJsonObject reply)
        {
            StatusMessage = "The reply could not be found.";
            return;
        }
        var entryId = ContentGraphJson.String(entry, "id") ?? string.Empty;
        var nodeId = ContentGraphJson.String(node, "id") ?? $"#{nodeIndex}";
        var replyId = ContentGraphJson.String(reply, "id") ?? $"#{replyIndex}";
        var cleanup = string.IsNullOrWhiteSpace(entryId) || string.IsNullOrWhiteSpace(replyId)
            ? new DialogueCleanupPlan([], [])
            : DialogueReferenceCleanup.PlanReplyRemoval(Workspace, entryId, [replyId]);
        var plan = new CascadePlan(
            "Delete reply",
            $"Reply '{replyId}' on node '{nodeId}' in dialogue '{entryId}' will be removed.",
            cleanup.Descriptions,
            () =>
            {
                ContentGraphJson.RemoveReference(replies, reply);
                cleanup.Apply();
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private async Task DeleteTreeNodeAsync(int entryIndex, int nodeIndex)
    {
        var entry = FindDialogueEntryAt(entryIndex);
        var nodes = entry?.Get("nodes") as ContentJsonArray;
        if (entry is null || nodes is null || nodeIndex < 0 || nodeIndex >= nodes.Items.Count ||
            nodes.Items[nodeIndex].Value is not ContentJsonObject node)
        {
            StatusMessage = "The node could not be found.";
            return;
        }
        var entryId = ContentGraphJson.String(entry, "id") ?? string.Empty;
        var nodeId = ContentGraphJson.String(node, "id") ?? string.Empty;
        var rootNodeId = ContentGraphJson.String(entry, "rootNodeId");
        if (!string.IsNullOrWhiteSpace(nodeId) && string.Equals(nodeId, rootNodeId, StringComparison.Ordinal))
        {
            if (nodes.Items.Count == 1)
            {
                await DeleteEntryAsync(entryIndex);
                return;
            }
            StatusMessage = "The root node cannot be deleted while other nodes remain. Set another node as root first.";
            return;
        }

        var replyRemovals = new List<(ContentJsonArray Array, ContentJsonObject Reply, string Description)>();
        if (node.Get("replies") is ContentJsonArray ownReplies)
        {
            foreach (var replyItem in ownReplies.Items)
            {
                if (replyItem.Value is not ContentJsonObject reply)
                    continue;
                var replyId = ContentGraphJson.String(reply, "id") ?? "(reply)";
                replyRemovals.Add((ownReplies, reply, $"Reply '{replyId}' on deleted node '{nodeId}'"));
            }
        }
        if (!string.IsNullOrWhiteSpace(nodeId))
        {
            for (var otherNodeIndex = 0; otherNodeIndex < nodes.Items.Count; otherNodeIndex++)
            {
                if (otherNodeIndex == nodeIndex ||
                    nodes.Items[otherNodeIndex].Value is not ContentJsonObject otherNode ||
                    otherNode.Get("replies") is not ContentJsonArray otherReplies)
                {
                    continue;
                }
                var otherNodeId = ContentGraphJson.String(otherNode, "id") ?? $"#{otherNodeIndex}";
                foreach (var replyItem in otherReplies.Items)
                {
                    if (replyItem.Value is not ContentJsonObject reply)
                        continue;
                    if (!string.Equals(ContentGraphJson.String(reply, "nextNodeId"), nodeId, StringComparison.Ordinal))
                        continue;
                    var replyId = ContentGraphJson.String(reply, "id") ?? "(reply)";
                    replyRemovals.Add((otherReplies, reply, $"Reply '{replyId}' on node '{otherNodeId}' referencing '{nodeId}'"));
                }
            }
        }

        var removedReplyIds = replyRemovals
            .Select(item => ContentGraphJson.String(item.Reply, "id"))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cleanup = string.IsNullOrWhiteSpace(entryId) || removedReplyIds.Count == 0
            ? new DialogueCleanupPlan([], [])
            : DialogueReferenceCleanup.PlanReplyRemoval(Workspace, entryId, removedReplyIds);
        var additional = replyRemovals.Select(item => item.Description)
            .Concat(cleanup.Descriptions)
            .ToArray();
        var plan = new CascadePlan(
            "Delete dialogue node",
            $"Node '{nodeId}' in dialogue '{entryId}' will be removed.",
            additional,
            () =>
            {
                ContentGraphJson.RemoveReference(nodes, node);
                foreach (var (array, reply, _) in replyRemovals)
                    ContentGraphJson.RemoveReference(array, reply);
                cleanup.Apply();
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private void NotifyLevelChanged()
    {
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(IsEntryLevel));
        OnPropertyChanged(nameof(IsTreeLevel));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(LevelTitle));
        OnPropertyChanged(nameof(BreadcrumbText));
        BackToEntryGraphCommand.NotifyCanExecuteChanged();
        DuplicateNodeCommand.NotifyCanExecuteChanged();
        SetAsRootCommand.NotifyCanExecuteChanged();
        NotifyDeleteSelectionCanExecuteChanged();
    }

    private ContentJsonArray? GetDialogues() =>
        ContentGraphJson.Array(ContentGraphJson.Root(Workspace, DialogueGraphProjector.Section), "dialogues");

    private ContentJsonObject? ResolveObject(string jsonPath) =>
        ContentGraphJson.ResolveObject(Workspace, DialogueGraphProjector.Section, jsonPath);

    private ContentJsonObject? FindDialogueEntryAt(int entryIndex)
    {
        var dialogues = GetDialogues();
        if (dialogues is null || entryIndex < 0 || entryIndex >= dialogues.Items.Count)
            return null;
        return dialogues.Items[entryIndex].Value as ContentJsonObject;
    }

    private ContentJsonObject? GetConversationEntry()
    {
        if (string.IsNullOrWhiteSpace(conversationEntryId))
            return null;
        return DialogueGraphProjector.FindEntry(Workspace, conversationEntryId)?.Entry;
    }

    private int GetConversationEntryIndex()
    {
        if (string.IsNullOrWhiteSpace(conversationEntryId))
            return -1;
        return DialogueGraphProjector.FindEntry(Workspace, conversationEntryId)?.Index ?? -1;
    }

    private static int FindItemIndex(ContentJsonArray array, ContentJsonNode node)
    {
        for (var index = 0; index < array.Items.Count; index++)
        {
            if (ReferenceEquals(array.Items[index].Value, node))
                return index;
        }
        return -1;
    }

    private static int ParseEntryIndex(string? jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath))
            return -1;
        var tokens = DialogueReferenceCleanup.ParseTokens(jsonPath);
        if (tokens.Length >= 2 && tokens[0] == "dialogues" && int.TryParse(tokens[1], out var index))
            return index;
        return -1;
    }

    private static bool ParseNodePath(string? jsonPath, out int entryIndex, out int nodeIndex)
    {
        entryIndex = -1;
        nodeIndex = -1;
        if (string.IsNullOrWhiteSpace(jsonPath))
            return false;
        var tokens = DialogueReferenceCleanup.ParseTokens(jsonPath);
        if (tokens.Length != 4 || tokens[0] != "dialogues" || tokens[2] != "nodes" ||
            !int.TryParse(tokens[1], out entryIndex) || !int.TryParse(tokens[3], out nodeIndex))
        {
            return false;
        }
        return true;
    }

    private static bool ParseReplyPath(string? jsonPath, out int entryIndex, out int nodeIndex, out int replyIndex)
    {
        entryIndex = -1;
        nodeIndex = -1;
        replyIndex = -1;
        if (string.IsNullOrWhiteSpace(jsonPath))
            return false;
        var tokens = DialogueReferenceCleanup.ParseTokens(jsonPath);
        if (tokens.Length != 6 || tokens[0] != "dialogues" || tokens[2] != "nodes" || tokens[4] != "replies" ||
            !int.TryParse(tokens[1], out entryIndex) ||
            !int.TryParse(tokens[3], out nodeIndex) ||
            !int.TryParse(tokens[5], out replyIndex))
        {
            return false;
        }
        return true;
    }

    private static string NextUniqueReplyId(ContentJsonObject entry)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entry.Get("nodes") is ContentJsonArray nodes)
        {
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
                        ContentGraphJson.String(reply, "id") is { Length: > 0 } replyId)
                    {
                        used.Add(replyId);
                    }
                }
            }
        }
        var candidate = "reply";
        var suffix = 2;
        while (used.Contains(candidate))
        {
            candidate = $"reply-{suffix}";
            suffix++;
        }
        return candidate;
    }

    private static string NextUniqueNodeId(ContentJsonObject entry, string entryId)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entry.Get("nodes") is ContentJsonArray nodes)
        {
            foreach (var nodeItem in nodes.Items)
            {
                if (nodeItem.Value is ContentJsonObject node &&
                    ContentGraphJson.String(node, "id") is { Length: > 0 } nodeId)
                {
                    used.Add(nodeId);
                }
            }
        }
        var baseId = string.IsNullOrWhiteSpace(entryId) ? "node" : $"{entryId}.node";
        var candidate = baseId;
        var suffix = 2;
        while (used.Contains(candidate))
        {
            candidate = $"{baseId}-{suffix}";
            suffix++;
        }
        return candidate;
    }

    private static string FirstLine(string text, int maxLength)
    {
        var firstLine = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;
        return firstLine.Length > maxLength ? firstLine[..maxLength] + "…" : firstLine;
    }
}
