using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed partial class AugmentationGraphEditorViewModel : ContentGraphEditorViewModel
{
    private readonly ContentTypeRegistration registration;

    public AugmentationGraphEditorViewModel(
        ContentPackWorkspace workspace,
        ContentTypeRegistration registration,
        Action onChanged,
        IDialogService? dialogs)
        : base(workspace, onChanged, dialogs)
    {
        ArgumentNullException.ThrowIfNull(registration);
        this.registration = registration;
    }

    protected override ContentGraphProjection BuildProjection() => AugmentationGraphProjector.Project(Workspace);

    protected override ContentJsonNode? ResolveInspectorNode(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node is null ? null : ContentGraphJson.ResolveObject(Workspace, AugmentationGraphProjector.Section, node.JsonPath);

    protected override ContentJsonSchema? ResolveInspectorSchema(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node is null
            ? null
            : ContentJsonSchemaCatalog.GetDefinitionSchema(AugmentationGraphProjector.Section, "/augmentations");

    protected override string BuildInspectorIdentity(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node?.Label ??
        (edge is null ? string.Empty : $"{edge.SourceNode.Label} requires {edge.TargetNode.Label}");

    protected override string BuildCountsText(ContentGraphProjection projection) =>
        $"{projection.Nodes.Count} augmentations · {projection.Edges.Count} prerequisites";

    protected override bool CanDeleteSelection() => SelectedNode is not null || SelectedEdge is not null;

    protected override void OnSelectionUpdated() => DuplicateNodeCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    public void CreateNode()
    {
        var augmentations = GetAugmentations();
        if (augmentations is null)
        {
            StatusMessage = "The augmentations document is not available.";
            return;
        }
        var identity = ContentNodeFactory.NextUniqueId(augmentations, registration, "new");
        var schema = ContentJsonSchemaCatalog.GetDefinitionSchema(AugmentationGraphProjector.Section, "/augmentations");
        var node = ContentNodeFactory.CreateDefinitionNode(registration, identity, schema);
        augmentations.Add(node);
        StatusMessage = string.Empty;
        SetPendingSelection(AugmentationGraphProjector.NodeId(identity), null);
        CommitChange();
    }

    private bool CanDuplicateNode() => SelectedNode is not null && !SelectedNode.IsMissingReference;

    [RelayCommand(CanExecute = nameof(CanDuplicateNode))]
    public void DuplicateNode()
    {
        var augmentations = GetAugmentations();
        if (augmentations is null || SelectedNode is null)
            return;
        var source = ContentGraphJson.ResolveObject(Workspace, AugmentationGraphProjector.Section, SelectedNode.JsonPath);
        if (source is null)
            return;
        var sourceIndex = FindItemIndex(augmentations, source);
        if (sourceIndex < 0)
            return;
        var existingId = ContentGraphJson.String(source, "id") ?? string.Empty;
        var newId = ContentNodeFactory.NextUniqueId(
            augmentations,
            registration,
            existingId.Length == 0 ? "copy" : $"{existingId}-copy");
        var clone = source.Clone();
        clone.Set("id", ContentJsonScalar.FromString(newId));
        augmentations.Insert(sourceIndex + 1, clone);
        StatusMessage = string.Empty;
        SetPendingSelection(AugmentationGraphProjector.NodeId(newId), null);
        CommitChange();
    }

    protected override bool TryConnect(string sourceNodeId, string targetNodeId)
    {
        var source = Nodes.FirstOrDefault(node => string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal));
        var target = Nodes.FirstOrDefault(node => string.Equals(node.Id, targetNodeId, StringComparison.Ordinal));
        if (source is null || target is null)
            return false;
        if (source.IsMissingReference || target.IsMissingReference ||
            string.IsNullOrWhiteSpace(source.DefinitionId) || string.IsNullOrWhiteSpace(target.DefinitionId))
        {
            StatusMessage = "Both ends of a prerequisite must be existing augmentations.";
            return false;
        }
        if (string.Equals(source.DefinitionId, target.DefinitionId, StringComparison.Ordinal))
        {
            StatusMessage = "An augmentation cannot require itself.";
            return false;
        }
        var dependent = ContentGraphJson.ResolveObject(Workspace, AugmentationGraphProjector.Section, target.JsonPath);
        if (dependent is null)
            return false;
        var prerequisites = dependent.Get("prerequisites") as ContentJsonArray;
        if (prerequisites is null)
        {
            prerequisites = new ContentJsonArray();
            dependent.Set("prerequisites", prerequisites);
        }
        foreach (var item in prerequisites.Items)
        {
            if (item.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar &&
                string.Equals(scalar.StringValue, source.DefinitionId, StringComparison.Ordinal))
            {
                StatusMessage = "That prerequisite already exists.";
                return false;
            }
        }
        prerequisites.Add(ContentJsonScalar.FromString(source.DefinitionId));
        StatusMessage = string.Empty;
        return true;
    }

    protected override async Task DeleteSelectionCoreAsync()
    {
        if (SelectedEdge is not null)
        {
            await DeleteEdgeAsync(SelectedEdge);
            return;
        }
        if (SelectedNode is not null)
            await DeleteNodeAsync(SelectedNode);
    }

    private async Task DeleteEdgeAsync(ContentGraphEdgeViewModel edge)
    {
        var root = ContentGraphJson.Root(Workspace, AugmentationGraphProjector.Section);
        var prerequisites = ResolvePrerequisiteArray(root, edge.JsonPath);
        if (root is null || prerequisites is null || edge.JsonPath is null)
        {
            StatusMessage = "The prerequisite could not be found.";
            return;
        }
        var index = ParseLastSegment(edge.JsonPath);
        if (index < 0 || index >= prerequisites.Items.Count)
        {
            StatusMessage = "The prerequisite could not be found.";
            return;
        }
        var plan = new CascadePlan(
            "Remove prerequisite",
            $"Prerequisite '{edge.SourceNode.Label}' will be removed from '{edge.TargetNode.Label}'.",
            [],
            () =>
            {
                prerequisites.RemoveAt(index);
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private async Task DeleteNodeAsync(ContentGraphNodeViewModel node)
    {
        var augmentations = GetAugmentations();
        var augmentation = ContentGraphJson.ResolveObject(Workspace, AugmentationGraphProjector.Section, node.JsonPath);
        if (augmentations is null || augmentation is null)
        {
            StatusMessage = "The augmentation could not be found.";
            return;
        }
        var id = ContentGraphJson.String(augmentation, "id") ?? string.Empty;
        var removals = new List<(ContentJsonArray Array, ContentJsonNode Node)>();
        var additional = new List<string>();
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (var item in augmentations.Items)
            {
                if (item.Value is not ContentJsonObject candidate ||
                    ReferenceEquals(candidate, augmentation))
                {
                    continue;
                }
                if (candidate.Get("prerequisites") is not ContentJsonArray prerequisites)
                    continue;
                foreach (var prerequisite in prerequisites.Items)
                {
                    if (prerequisite.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar &&
                        string.Equals(scalar.StringValue, id, StringComparison.Ordinal))
                    {
                        removals.Add((prerequisites, scalar));
                        var dependentLabel = ContentGraphJson.String(candidate, "name") ??
                            ContentGraphJson.String(candidate, "id") ?? "(augmentation)";
                        additional.Add($"Prerequisite of augmentation '{dependentLabel}'");
                    }
                }
            }
        }

        var plan = new CascadePlan(
            "Delete augmentation",
            $"Augmentation '{node.Label}' ({id}) will be removed.",
            additional,
            () =>
            {
                ContentGraphJson.RemoveReference(augmentations, augmentation);
                foreach (var (array, prerequisiteNode) in removals)
                    ContentGraphJson.RemoveReference(array, prerequisiteNode);
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private ContentJsonArray? GetAugmentations() =>
        ContentGraphJson.Array(ContentGraphJson.Root(Workspace, AugmentationGraphProjector.Section), "augmentations");

    private static ContentJsonArray? ResolvePrerequisiteArray(ContentJsonObject? root, string? jsonPath)
    {
        if (root is null || string.IsNullOrWhiteSpace(jsonPath))
            return null;
        var lastSlash = jsonPath.LastIndexOf('/');
        if (lastSlash <= 0)
            return null;
        var parentPath = jsonPath[..lastSlash];
        return ContentJsonPath.TryResolve(root, parentPath, out var node) ? node as ContentJsonArray : null;
    }

    private static int ParseLastSegment(string jsonPath)
    {
        var lastSlash = jsonPath.LastIndexOf('/');
        return lastSlash >= 0 && int.TryParse(jsonPath[(lastSlash + 1)..], out var index) ? index : -1;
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
}
