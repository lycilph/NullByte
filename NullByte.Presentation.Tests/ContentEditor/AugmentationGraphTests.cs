using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Graphs;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class AugmentationGraphTests
{
    [Fact]
    public void Project_CheckedInContent_ProducesPrerequisiteEdges()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);

        var projection = AugmentationGraphProjector.Project(workspace);

        Assert.Equal(25, projection.Nodes.Count(node => !node.IsMissingReference));
        Assert.DoesNotContain(projection.Nodes, node => node.IsMissingReference);
        Assert.Contains(projection.Edges, edge =>
            edge.Label == "requires" &&
            projection.Nodes.Single(node => node.Id == edge.SourceId).DefinitionId == "neural-overclock" &&
            projection.Nodes.Single(node => node.Id == edge.TargetId).DefinitionId == "cache-optimizer");
        Assert.All(projection.Edges, edge => Assert.False(edge.IsInvalid));
    }

    [Fact]
    public void Project_MissingPrerequisite_CreatesPlaceholderNodeAndInvalidEdge()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var augmentations = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("augmentations")!.Root).Get("augmentations"));
        var first = Assert.IsType<ContentJsonObject>(augmentations.Items[0].Value);
        var prerequisites = Assert.IsType<ContentJsonArray>(first.Get("prerequisites"));
        prerequisites.Add(ContentJsonScalar.FromString("no-such-augmentation"));

        var projection = AugmentationGraphProjector.Project(workspace);

        Assert.Contains(projection.Nodes, node =>
            node.IsMissingReference && node.Label == "no-such-augmentation");
        Assert.Contains(projection.Edges, edge => edge.IsInvalid);
    }

    [Fact]
    public async Task ConnectAndDisconnect_UpdatesDependentPrerequisites()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "augmentations.augmentations");
        var graph = Assert.IsType<AugmentationGraphEditorViewModel>(viewModel.ActiveGraph);
        var source = graph.Nodes.Single(node => node.DefinitionId == "neural-overclock");
        var target = graph.Nodes.Single(node => node.DefinitionId == "wetware-compiler");

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);

        var prerequisites = ReadPrerequisites(workspace, "wetware-compiler");
        Assert.Contains(prerequisites.Items, item =>
            item.Value is ContentJsonScalar scalar && scalar.StringValue == "neural-overclock");
        var edgeCount = graph.Edges.Count;
        var edge = graph.Edges.Single(item => item.SourceNode.DefinitionId == "neural-overclock" &&
            item.TargetNode.DefinitionId == "wetware-compiler");
        graph.SelectEdge(edge);
        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(edgeCount - 1, graph.Edges.Count);
        Assert.DoesNotContain(ReadPrerequisites(workspace, "wetware-compiler").Items, item =>
            item.Value is ContentJsonScalar scalar && scalar.StringValue == "neural-overclock");
    }

    [Fact]
    public void Connect_RejectsSelfAndDuplicatePrerequisite()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "augmentations.augmentations");
        var graph = Assert.IsType<AugmentationGraphEditorViewModel>(viewModel.ActiveGraph);
        var neural = graph.Nodes.Single(node => node.DefinitionId == "neural-overclock");
        var cache = graph.Nodes.Single(node => node.DefinitionId == "cache-optimizer");

        graph.StartConnection(neural.OutputConnector);
        graph.CompleteConnection(neural.InputConnector);
        Assert.Contains("cannot require itself", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);

        graph.StartConnection(neural.OutputConnector);
        graph.CompleteConnection(cache.InputConnector);
        Assert.Contains("already exists", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Single(ReadPrerequisites(workspace, "cache-optimizer").Items);
    }

    [Fact]
    public async Task DeleteAugmentation_WithDependents_ConfirmsAndCleansPrerequisites()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService { ConfirmationResult = false };
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "augmentations.augmentations");
        var graph = Assert.IsType<AugmentationGraphEditorViewModel>(viewModel.ActiveGraph);
        var neural = graph.Nodes.Single(node => node.DefinitionId == "neural-overclock");
        graph.SelectNode(neural);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);
        Assert.Equal(1, dialogs.ConfirmCount);
        Assert.Contains("cache optimizer", Assert.Single(dialogs.Messages), StringComparison.Ordinal);
        Assert.Contains(ReadAugmentations(workspace).Items, item =>
            item.Value is ContentJsonObject obj && obj.Get("id") is ContentJsonScalar scalar && scalar.StringValue == "neural-overclock");

        dialogs.ConfirmationResult = true;
        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.DoesNotContain(ReadAugmentations(workspace).Items, item =>
            item.Value is ContentJsonObject obj && obj.Get("id") is ContentJsonScalar scalar && scalar.StringValue == "neural-overclock");
        Assert.DoesNotContain(ReadPrerequisites(workspace, "cache-optimizer").Items, item =>
            item.Value is ContentJsonScalar scalar && scalar.StringValue == "neural-overclock");
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public async Task DeleteAugmentation_WithoutDependents_DoesNotConfirm()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "augmentations.augmentations");
        var graph = Assert.IsType<AugmentationGraphEditorViewModel>(viewModel.ActiveGraph);
        var leaf = graph.Nodes.Single(node => node.DefinitionId == "cache-optimizer");
        Assert.DoesNotContain(graph.Edges, edge => edge.SourceNode.Id == leaf.Id);
        graph.SelectNode(leaf);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.DoesNotContain(ReadAugmentations(workspace).Items, item =>
            item.Value is ContentJsonObject obj && obj.Get("id") is ContentJsonScalar scalar && scalar.StringValue == "cache-optimizer");
    }

    private static ContentJsonArray ReadAugmentations(ContentPackWorkspace workspace) =>
        Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("augmentations")!.Root).Get("augmentations"));

    private static ContentJsonArray ReadPrerequisites(ContentPackWorkspace workspace, string augmentationId)
    {
        var augmentation = ReadAugmentations(workspace).Items
            .Select(item => item.Value)
            .OfType<ContentJsonObject>()
            .Single(obj => obj.Get("id") is ContentJsonScalar scalar && scalar.StringValue == augmentationId);
        return Assert.IsType<ContentJsonArray>(augmentation.Get("prerequisites"));
    }
}
