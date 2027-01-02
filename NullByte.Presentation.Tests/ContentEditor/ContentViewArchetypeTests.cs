using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Graphs;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentViewArchetypeTests
{
    [Fact]
    public void SelectBalanceContentType_CreatesTableAndRoutesEditsThroughWorkspace()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        var balance = viewModel.ContentTypes.Single(item => item.Registration.Identifier == "balance.balance");

        viewModel.SelectedContentType = balance;

        Assert.True(viewModel.IsBalanceView);
        Assert.False(viewModel.IsListFormView);
        Assert.NotNull(viewModel.BalanceTable);
        var row = viewModel.BalanceTable!.Groups.SelectMany(group => group.Rows)
            .Single(item => item.Key == "hackBalanceFactor");

        row.Value = "300";

        Assert.Contains("balance.json", viewModel.DirtyDocumentPaths);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
        Assert.Null(viewModel.BalanceTable.Groups.SelectMany(group => group.Rows)
            .Single(item => item.Key == "hackBalanceFactor").Error);
        Assert.Contains("300", workspace.FindDocumentBySection("balance")!.Serialize(), StringComparison.Ordinal);
    }

    [Fact]
    public void SelectListContentType_RemainsListFormView()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());
        var entries = viewModel.ContentTypes.Single(item => item.Registration.Identifier == "narrative.entries");

        viewModel.SelectedContentType = entries;

        Assert.True(viewModel.IsListFormView);
        Assert.False(viewModel.IsBalanceView);
        Assert.Null(viewModel.BalanceTable);
        Assert.Equal(ContentViewArchetype.ListForm, viewModel.CurrentViewArchetype);
    }

    [Fact]
    public void InvalidBalanceEdit_DoesNotDirtyWorkspace()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "balance.balance");
        var row = viewModel.BalanceTable!.Groups.SelectMany(group => group.Rows)
            .Single(item => item.Key == "hackBalanceFactor");

        row.Value = "invalid";

        Assert.NotNull(row.Error);
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.Empty(viewModel.Workspace.Diagnostics);
    }

    [Fact]
    public void SelectGraphContentTypes_CreatesTypedEditors()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());

        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        Assert.True(viewModel.IsGraphView);
        Assert.False(viewModel.IsListFormView);
        Assert.Null(viewModel.BalanceTable);

        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "augmentations.augmentations");
        Assert.IsType<AugmentationGraphEditorViewModel>(viewModel.ActiveGraph);

        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        Assert.True(viewModel.IsDialogueGraphView);
        Assert.False(viewModel.IsDialogueTreeView);

        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.entries");
        Assert.Null(viewModel.ActiveGraph);
        Assert.True(viewModel.IsListFormView);
    }

    [Fact]
    public void JsonModeBalanceEdit_RefreshesTableWhenReturningToStructured()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "balance.balance");
        viewModel.ShowJsonEditorCommand.Execute(null);
        var jsonEditor = viewModel.JsonEditor!;
        var updated = jsonEditor.Text.Replace(
            "\"hackBalanceFactor\": 240",
            "\"hackBalanceFactor\": 300",
            StringComparison.Ordinal);
        Assert.NotEqual(jsonEditor.Text, updated);

        jsonEditor.Text = updated;
        viewModel.ShowStructuredEditorCommand.Execute(null);

        var row = viewModel.BalanceTable!.Groups.SelectMany(group => group.Rows)
            .Single(item => item.Key == "hackBalanceFactor");
        Assert.Equal("300", row.Value);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public void TogglePanels_UpdatesCollapsedStateAndLabels()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());

        Assert.False(viewModel.IsDefinitionPanelCollapsed);
        Assert.False(viewModel.IsDiagnosticsPanelCollapsed);
        Assert.Equal("Collapse", viewModel.DiagnosticsPanelToggleLabel);

        viewModel.ToggleDefinitionPanelCommand.Execute(null);
        viewModel.ToggleDiagnosticsPanelCommand.Execute(null);

        Assert.True(viewModel.IsDefinitionPanelCollapsed);
        Assert.True(viewModel.IsDiagnosticsPanelCollapsed);
        Assert.Equal("Expand", viewModel.DiagnosticsPanelToggleLabel);

        viewModel.ToggleDefinitionPanelCommand.Execute(null);
        viewModel.ToggleDiagnosticsPanelCommand.Execute(null);

        Assert.False(viewModel.IsDefinitionPanelCollapsed);
        Assert.False(viewModel.IsDiagnosticsPanelCollapsed);
        Assert.Equal("Collapse", viewModel.DiagnosticsPanelToggleLabel);
    }

    [Fact]
    public void GraphLayout_ResetsMovedNodesToDeterministicLayoutAndRequestsFit()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var node = graph.Nodes.Single(item => item.Label == "home");
        var original = node.LocationPoint;
        node.LocationPoint = new ContentGraphPoint(original.X + 501, original.Y + 222);
        var fitBefore = graph.FitRequest;

        graph.LayoutCommand.Execute(null);

        var laidOut = graph.Nodes.Single(item => item.Label == "home");
        Assert.Equal(original, laidOut.LocationPoint);
        Assert.NotEqual(new ContentGraphPoint(original.X + 501, original.Y + 222), laidOut.LocationPoint);
        Assert.Equal(fitBefore + 1, graph.FitRequest);
    }

    [Fact]
    public void GraphNodeMove_IsSessionOnlyAndSurvivesRefresh()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        var node = graph.Nodes.Single(item => item.Label == "home");
        var original = node.LocationPoint;
        var moved = new ContentGraphPoint(original.X + 137, original.Y + 61);

        node.LocationPoint = moved;

        Assert.Equal(moved, node.LocationPoint);
        Assert.False(viewModel.HasUnsavedChanges);
        graph.Refresh(viewModel.Diagnostics);
        Assert.Equal(moved, graph.Nodes.Single(item => item.Label == "home").LocationPoint);

        var secondViewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        secondViewModel.SelectedContentType = secondViewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "network.servers");
        var secondGraph = Assert.IsType<ServerGraphEditorViewModel>(secondViewModel.ActiveGraph);
        Assert.Equal(original, secondGraph.Nodes.Single(item => item.Label == "home").LocationPoint);
        Assert.NotEqual(moved, secondGraph.Nodes.Single(item => item.Label == "home").LocationPoint);
    }

    [Fact]
    public void SelectDiagnostic_NavigatesToServerConnectionEdge()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.entries");

        viewModel.SelectedDiagnostic = new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            "content.test",
            "Connection problem",
            SourceFile: "network-connections.json",
            DefinitionId: null,
            JsonPath: "/connections/0");

        Assert.Equal("network.servers", viewModel.SelectedContentType!.Registration.Identifier);
        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        Assert.Equal("connection:0", graph.SelectedEdge?.Id);
        Assert.Equal("/connections/0", graph.SelectedPropertyPath);
        Assert.Equal("/connections/0", viewModel.SelectedPropertyPath);
    }

    [Fact]
    public void SelectDiagnostic_NavigatesToServerNodeAndHighlightsField()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());

        viewModel.SelectedDiagnostic = new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            "content.test",
            "Bad hostname",
            SourceFile: "servers.json",
            DefinitionId: null,
            JsonPath: "/servers/1/hostname");

        var graph = Assert.IsType<ServerGraphEditorViewModel>(viewModel.ActiveGraph);
        Assert.Equal("/servers/1", graph.SelectedNode?.JsonPath);
        Assert.Equal("/servers/1/hostname", graph.SelectedPropertyPath);
        Assert.True(graph.DefinitionEditor!.FindField("hostname")!.IsHighlighted);
    }

    [Fact]
    public void SelectDiagnostic_NavigatesToBalanceRow()
    {
        using var content = new TemporaryContent();
        var viewModel = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(content.Path),
            ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.entries");

        viewModel.SelectedDiagnostic = new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            "content.test",
            "Bad balance value",
            SourceFile: "balance.json",
            JsonPath: "/hackBalanceFactor");

        Assert.Equal("balance.balance", viewModel.SelectedContentType!.Registration.Identifier);
        var highlighted = Assert.Single(viewModel.BalanceTable!.Rows, row => row.IsHighlighted);
        Assert.Equal("hackBalanceFactor", highlighted.Key);
        Assert.Equal("/hackBalanceFactor", viewModel.SelectedPropertyPath);
    }

    [Fact]
    public void SelectDiagnostic_NavigatesToDialogueTreeReply()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var scene = graph.Nodes.Single(node => node.DefinitionId == "scene.baseline");
        graph.OpenConversation(scene);
        var entryIndex = DialogueGraphProjector.FindEntry(workspace, "scene.baseline")!.Value.Index;

        viewModel.SelectedDiagnostic = new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            "content.test",
            "Bad reply",
            SourceFile: "narrative-dialogues.json",
            JsonPath: $"/dialogues/{entryIndex}/nodes/0/replies/0");

        Assert.Equal($"reply:{entryIndex}:0:0", graph.SelectedEdge?.Id);
        Assert.Equal($"/dialogues/{entryIndex}/nodes/0/replies/0", graph.SelectedPropertyPath);
    }
}
