using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Graphs;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ServerGraphTests
{
    [Fact]
    public void Project_CheckedInContent_ProducesServerNodesAndDirectedConnectionEdges()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);

        var projection = ServerGraphProjector.Project(workspace);

        Assert.Equal(50, projection.Nodes.Count(node => !node.IsMissingReference));
        Assert.DoesNotContain(projection.Nodes, node => node.IsMissingReference);
        Assert.Equal(68, projection.Edges.Count);
        var home = Assert.Single(projection.Nodes, node => node.Badge == "HOME");
        Assert.Equal("home", home.Label);
        Assert.All(projection.Edges, edge => Assert.False(edge.IsInvalid));
        var firstConnection = projection.Edges.Single(edge => edge.Id == "connection:0");
        Assert.Equal("n00dles", projection.Nodes.Single(node => node.Id == firstConnection.SourceId).Label);
        Assert.Equal("foodnstuff", projection.Nodes.Single(node => node.Id == firstConnection.TargetId).Label);
        Assert.Equal($"server:{ServersWorkspace()}", home.Id);
    }

    [Fact]
    public void Project_MissingEndpoint_CreatesInvalidEdgeAndPlaceholderNode()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var connections = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.connections")!.Root).Get("connections"));
        var bad = new ContentJsonObject()
            .Set("from", ContentJsonScalar.FromString("missing-server-id"))
            .Set("to", ContentJsonScalar.FromString("also-missing"));
        connections.Add(bad);

        var projection = ServerGraphProjector.Project(workspace);

        var edge = projection.Edges.Single(item => item.Id == $"connection:{connections.Items.Count - 1}");
        Assert.True(edge.IsInvalid);
        Assert.Contains(projection.Nodes, node => node.IsMissingReference && node.Label == "missing-server-id");
        Assert.Contains(projection.Nodes, node => node.IsMissingReference && node.Label == "also-missing");
    }

    [Fact]
    public void Layout_CheckedInProjection_IsDeterministicAndFlowsLeftToRight()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var projection = ServerGraphProjector.Project(workspace);

        var first = ContentGraphLayoutEngine.Compute(projection);
        var second = ContentGraphLayoutEngine.Compute(projection);

        Assert.Equal(projection.Nodes.Count, first.Positions.Count);
        foreach (var (id, position) in first.Positions)
            Assert.Equal(position, second.Positions[id]);
        foreach (var edge in projection.Edges.Where(edge => edge.SourceId != edge.TargetId))
        {
            Assert.True(first.Positions[edge.SourceId].X < first.Positions[edge.TargetId].X);
        }
    }

    [Fact]
    public async Task SelectNode_ShowsInspectorAndEditsBackingServer()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var node = graph.Nodes.Single(item => item.Label == "n00dles");

        graph.SelectNode(node);

        Assert.Same(node, graph.SelectedNode);
        Assert.NotNull(graph.DefinitionEditor);
        var hostname = graph.DefinitionEditor!.FindField("hostname")!;
        hostname.Value = "n00dles-renamed";

        Assert.Null(hostname.Error);
        Assert.Contains("n00dles-renamed", workspace.FindDocumentBySection("network.servers")!.Serialize(), StringComparison.Ordinal);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.Same(node, graph.SelectedNode);
        Assert.Equal("n00dles-renamed", graph.SelectedNode!.Label);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Connect_AddsConnectionAndRejectsDuplicatesAndSelfLinks()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var source = graph.Nodes.Single(item => item.Label == "home");
        var target = graph.Nodes.Single(item => item.Label == "foodnstuff");
        var connections = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.connections")!.Root).Get("connections"));
        var before = connections.Items.Count;

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);

        Assert.Equal(before + 1, connections.Items.Count);
        Assert.Equal(ReadServerId(source), GetString(connections, before, "from"));
        Assert.Equal(ReadServerId(target), GetString(connections, before, "to"));
        var newEdge = Assert.IsType<ContentGraphEdgeViewModel>(graph.SelectedEdge);
        Assert.Equal(source.Id, newEdge.SourceNode.Id);
        Assert.Equal(target.Id, newEdge.TargetNode.Id);

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);
        Assert.Equal(before + 1, connections.Items.Count);

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(source.InputConnector);
        Assert.Equal(before + 1, connections.Items.Count);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task DeleteSelectedEdge_RemovesOnlyThatConnectionWithoutConfirmation()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var edge = graph.Edges.Single(item => item.Id == "connection:0");
        graph.SelectEdge(edge);
        var connections = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.connections")!.Root).Get("connections"));
        var before = connections.Items.Count;

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(before - 1, connections.Items.Count);
        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.Null(graph.SelectedEdge);
    }

    [Fact]
    public async Task DeleteServer_WithDependents_ConfirmsAndCascadesAllReferences()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var factionBackdoored = AddFactionBackdooredServer(workspace, "n00dles");
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var node = graph.Nodes.Single(item => item.Label == "n00dles");
        var deletedServerId = ReadServerId(node);
        graph.SelectNode(node);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        var message = Assert.Single(dialogs.Messages);
        Assert.Contains("Delete server", message, StringComparison.Ordinal);
        Assert.Contains("n00dles", message, StringComparison.Ordinal);
        Assert.Contains("Connection", message, StringComparison.Ordinal);
        Assert.Contains("Discovery", message, StringComparison.Ordinal);
        Assert.Contains("backdoored server requirement", message, StringComparison.Ordinal);

        var servers = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.servers")!.Root).Get("servers"));
        Assert.DoesNotContain(servers.Items, item => item.Value is ContentJsonObject obj && GetString(obj, "id") == deletedServerId);
        var connections = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.connections")!.Root).Get("connections"));
        Assert.DoesNotContain(connections.Items, item =>
            item.Value is ContentJsonObject obj &&
            (GetString(obj, "from") == deletedServerId || GetString(obj, "to") == deletedServerId));
        var files = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.files")!.Root).Get("files"));
        Assert.DoesNotContain(files.Items, item =>
            item.Value is ContentJsonObject obj && GetString(obj, "serverId") == deletedServerId);
        var discoveries = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("narrative.discoveries")!.Root).Get("discoveries"));
        Assert.DoesNotContain(discoveries.Items, item =>
            item.Value is ContentJsonObject obj &&
            string.Equals(GetString(obj, "hostname"), "n00dles", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(factionBackdoored.Items, item =>
            item.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar &&
            string.Equals(scalar.StringValue, "n00dles", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.IsError);
        Assert.Null(graph.SelectedNode);
    }

    [Fact]
    public async Task DeleteServer_CancelledConfirmation_LeavesDocumentsUnchanged()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService { ConfirmationResult = false };
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var before = workspace.Documents.Select(document => document.Serialize()).ToArray();
        graph.SelectNode(graph.Nodes.Single(item => item.Label == "n00dles"));

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        Assert.Equal(before, workspace.Documents.Select(document => document.Serialize()).ToArray());
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.NotNull(graph.SelectedNode);
    }

    [Fact]
    public async Task DeleteServer_WithoutConfirmationService_CancelsCascade()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var before = workspace.Documents.Select(document => document.Serialize()).ToArray();
        graph.SelectNode(graph.Nodes.Single(item => item.Label == "n00dles"));

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(before, workspace.Documents.Select(document => document.Serialize()).ToArray());
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.NotNull(graph.SelectedNode);
    }

    [Fact]
    public async Task DeleteHomeServer_IsBlockedWithExplanation()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.SelectNode(graph.Nodes.Single(item => item.Definition.Badge == "HOME"));
        var before = workspace.FindDocumentBySection("network.servers")!.Serialize();

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.Contains("home server", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, workspace.FindDocumentBySection("network.servers")!.Serialize());
    }

    [Fact]
    public void CreateAndDuplicateNode_AddUniqueServersWithoutCopyingConnections()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var servers = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.servers")!.Root).Get("servers"));
        var connections = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("network.connections")!.Root).Get("connections"));
        var beforeNodes = graph.Nodes.Count;
        var beforeConnections = connections.Items.Count;

        graph.CreateNodeCommand.Execute(null);

        Assert.Equal(beforeNodes + 1, graph.Nodes.Count);
        Assert.NotNull(graph.SelectedNode);
        Assert.NotNull(graph.SelectedNode!.DefinitionId);
        graph.DuplicateNodeCommand.Execute(null);

        Assert.Equal(beforeNodes + 2, graph.Nodes.Count);
        Assert.Equal(beforeConnections, connections.Items.Count);
        var ids = servers.Items
            .Select(item => item.Value as ContentJsonObject)
            .Where(obj => obj is not null)
            .Select(obj => GetString(obj!, "id"))
            .ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
    }

    private static string ServersWorkspace()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        return Assert.Single(ServerGraphProjector.Project(workspace).Nodes, node => node.Badge == "HOME")
            .DefinitionId!;
    }

    private static string ReadServerId(ContentGraphNodeViewModel node) => node.DefinitionId!;

    private static ContentJsonArray AddFactionBackdooredServer(ContentPackWorkspace workspace, string hostname)
    {
        var factions = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("factions")!.Root).Get("factions"));
        var faction = Assert.IsType<ContentJsonObject>(factions.Items[0].Value);
        var requirements = Assert.IsType<ContentJsonObject>(faction.Get("requirements"));
        var backdoored = Assert.IsType<ContentJsonArray>(requirements.Get("backdooredServers"));
        backdoored.Add(ContentJsonScalar.FromString(hostname));
        return backdoored;
    }

    private static string? GetString(ContentJsonArray array, int index, string property) =>
        array.Items[index].Value is ContentJsonObject obj ? GetString(obj, property) : null;

    private static string? GetString(ContentJsonObject obj, string property) =>
        obj.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar ? scalar.StringValue : null;
}
