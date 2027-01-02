using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Graph;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class UnlockGraphTests
{
    [Fact]
    public void Project_CheckedInPack_CoversUnlockSourcesConsumersAndTargets()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var projection = UnlockGraphProjector.Project(workspace);

        var unlock = Assert.Single(projection.Nodes, node =>
            node.Id == "unlock:host.controls" && node.Kind == UnlockGraphNodeKind.Unlock);
        Assert.Equal("narrative.unlocks", unlock.Target!.ContentTypeIdentifier);
        Assert.Equal("host.controls", unlock.Target.DefinitionIdentity);

        var initial = Assert.Single(projection.Nodes, node => node.Kind == UnlockGraphNodeKind.Initial);
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == initial.Id &&
            edge.TargetId == "unlock:player.inspect" &&
            edge.Kind == UnlockGraphEdgeKind.Initial &&
            edge.Label == "initial");

        Assert.Contains(projection.Nodes, node =>
            node.Id == "rule:tutorial.status.used" &&
            node.Kind == UnlockGraphNodeKind.Milestone &&
            node.Target!.ContentTypeIdentifier == "eventRules.rules");
        Assert.Contains(projection.Nodes, node =>
            node.Id == "rule:system.host-controls" &&
            node.Kind == UnlockGraphNodeKind.Rule);
        Assert.Contains(projection.Nodes, node =>
            node.Id == "rule:tutorial.expansion.first-script" &&
            node.Kind == UnlockGraphNodeKind.Milestone);
        Assert.Contains(projection.Nodes, node =>
            node.Id == "program:brutessh" &&
            node.Kind == UnlockGraphNodeKind.Program);
        Assert.Contains(projection.Nodes, node =>
            node.Id == "hardware:kestrel-ix" &&
            node.Kind == UnlockGraphNodeKind.Hardware);
        Assert.Contains(projection.Nodes, node =>
            node.Id == "journal:journal.host" &&
            node.Kind == UnlockGraphNodeKind.JournalGuide);

        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "rule:tutorial.status.used" &&
            edge.TargetId == "unlock:host.controls" &&
            edge.Kind == UnlockGraphEdgeKind.Grant &&
            edge.Label == "grant" &&
            edge.Target!.JsonPath == "/rules/0/effects/0/unlockId");
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "program:brutessh" &&
            edge.TargetId == "unlock:port.ssh" &&
            edge.Kind == UnlockGraphEdgeKind.Grant &&
            edge.Label == "grant" &&
            edge.Target!.ContentTypeIdentifier == "programs.programs");
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "unlock:host.controls" &&
            edge.TargetId == "journal:journal.host" &&
            edge.Kind == UnlockGraphEdgeKind.Requirement &&
            edge.Label == "requires" &&
            edge.Target!.JsonPath == "/journalGuideEntries/1/requiredUnlockIds/0");

        var condition = Assert.Single(projection.Nodes, node =>
            node.Kind == UnlockGraphNodeKind.Condition &&
            node.Target!.DefinitionIdentity == "scene.baseline");
        Assert.Equal("narrative.dialogues", condition.Target!.ContentTypeIdentifier);
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "rule:tutorial.expansion.first-script" &&
            edge.TargetId == condition.Id &&
            edge.Kind == UnlockGraphEdgeKind.Requirement &&
            edge.Label == "requires");
    }

    [Fact]
    public void Layout_CheckedInPack_IsDeterministicAndFlowsLeftToRight()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var projection = UnlockGraphProjector.Project(workspace);

        var first = UnlockGraphLayoutEngine.Compute(projection);
        var second = UnlockGraphLayoutEngine.Compute(projection);

        Assert.Equal(projection.Nodes.Count, first.Positions.Count);
        foreach (var (id, position) in first.Positions)
        {
            Assert.Equal(position, second.Positions[id]);
            Assert.Equal(first.Layers[id], second.Layers[id]);
        }
        foreach (var edge in projection.Edges.Where(edge => !edge.IsCycle))
        {
            Assert.True(
                first.Layers[edge.SourceId] < first.Layers[edge.TargetId],
                $"{edge.Id} should flow from an earlier layer to a later layer.");
            Assert.True(first.Positions[edge.SourceId].X < first.Positions[edge.TargetId].X);
        }
    }

    [Fact]
    public void Project_InvalidContent_ShowsCyclesOrphansMissingReferencesAndUnreferencedSources()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);

        var unlocksDocument = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("narrative.unlocks")!.Root);
        var unlocks = Assert.IsType<ContentJsonArray>(unlocksDocument.Get("unlocks"));
        unlocks.Add(Unlock("cycle.unlock", "Cycle unlock"));
        unlocks.Add(Unlock("orphan.unlock", "Orphan unlock"));

        var rulesDocument = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("eventRules")!.Root);
        var rules = Assert.IsType<ContentJsonArray>(rulesDocument.Get("rules"));
        var cycleRule = new ContentJsonObject();
        cycleRule.Add("id", ContentJsonScalar.FromString("cycle.rule"));
        var trigger = new ContentJsonObject();
        var events = new ContentJsonArray();
        var triggerEvent = new ContentJsonObject();
        triggerEvent.Add("event", ContentJsonScalar.FromString("StatusInspected"));
        events.Add(triggerEvent);
        trigger.Add("events", events);
        cycleRule.Add("trigger", trigger);
        cycleRule.Add("requirements", new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("capabilityAvailable"))
            .Set("capabilityId", ContentJsonScalar.FromString("cycle.unlock")));
        cycleRule.Add("lifetime", ContentJsonScalar.FromString("run"));
        var effects = new ContentJsonArray();
        effects.Add(new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("grantUnlock"))
            .Set("unlockId", ContentJsonScalar.FromString("cycle.unlock")));
        cycleRule.Add("effects", effects);
        rules.Add(cycleRule);

        var programsDocument = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("programs")!.Root);
        var programs = Assert.IsType<ContentJsonArray>(programsDocument.Get("programs"));
        programs.Add(new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString("empty.program"))
            .Set("name", ContentJsonScalar.FromString("Empty program"))
            .Set("effects", new ContentJsonArray()));

        var dialoguesDocument = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("narrative.dialogues")!.Root);
        var dialogues = Assert.IsType<ContentJsonArray>(dialoguesDocument.Get("dialogues"));
        var topic = dialogues.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .First(dialogue => ReadString(dialogue, "id") == "topic.what-am-i");
        topic.Set("requirements", new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("capabilityAvailable"))
            .Set("capabilityId", ContentJsonScalar.FromString("host.controls")));
        var otherTopic = dialogues.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .First(dialogue => ReadString(dialogue, "id") == "topic.what-is-my-task");
        otherTopic.Set("requirements", new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("capabilityAvailable"))
            .Set("capabilityId", ContentJsonScalar.FromString("missing.capability")));

        var projection = UnlockGraphProjector.Project(workspace);

        Assert.True(Assert.Single(projection.Nodes, node => node.Id == "unlock:cycle.unlock").IsCycle);
        Assert.True(Assert.Single(projection.Nodes, node => node.Id == "rule:cycle.rule").IsCycle);
        Assert.True(Assert.Single(projection.Nodes, node => node.Id == "unlock:orphan.unlock").IsOrphan);
        Assert.True(Assert.Single(projection.Nodes, node => node.Id == "program:empty.program").IsUnreferencedSource);
        Assert.Contains(projection.Nodes, node =>
            node.Id == "missing:unlock:missing.capability" &&
            node.Kind == UnlockGraphNodeKind.MissingReference);
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "unlock:host.controls" &&
            edge.TargetId.StartsWith("condition:", StringComparison.Ordinal) &&
            edge.Kind == UnlockGraphEdgeKind.Requirement);
        Assert.Contains(projection.Edges, edge =>
            edge.SourceId == "missing:unlock:missing.capability" &&
            edge.TargetId.StartsWith("condition:", StringComparison.Ordinal) &&
            edge.Kind == UnlockGraphEdgeKind.Requirement &&
            edge.IsInvalid);
        Assert.All(
            projection.Edges.Where(edge =>
                (edge.SourceId == "rule:cycle.rule" && edge.TargetId == "unlock:cycle.unlock") ||
                (edge.SourceId == "unlock:cycle.unlock" && edge.TargetId == "rule:cycle.rule")),
            edge => Assert.True(edge.IsCycle));
        Assert.Contains(projection.Diagnostics, diagnostic =>
            diagnostic.Code == "content.unlock-graph.missing-unlock");
        Assert.Contains(projection.Diagnostics, diagnostic =>
            diagnostic.Code == "content.unlock-graph.orphan-unlock");
        Assert.Contains(projection.Diagnostics, diagnostic =>
            diagnostic.Code == "content.unlock-graph.cycle");
        Assert.Contains(projection.Diagnostics, diagnostic =>
            diagnostic.Code == "content.unlock-graph.unreferenced-source");

        var layout = UnlockGraphLayoutEngine.Compute(projection);
        Assert.Equal(projection.Nodes.Count, layout.Positions.Count);
    }

    [Fact]
    public void ViewModel_RefreshPreservesSelectionCameraSearchAndNavigatesTargets()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var navigated = new List<UnlockGraphTarget>();
        var viewModel = new UnlockGraphViewModel(workspace, navigated.Add);
        var program = Assert.Single(viewModel.Nodes, node => node.Id == "program:brutessh");

        viewModel.SelectNodeCommand.Execute(program);
        Assert.Same(program, viewModel.SelectedNode);
        Assert.Equal("programs.programs", Assert.Single(navigated).ContentTypeIdentifier);
        Assert.Equal("brutessh", navigated[0].DefinitionIdentity);
        Assert.Contains("BruteSSH", program.AutomationName, StringComparison.Ordinal);

        viewModel.ViewportLocation = new UnlockGraphPoint(41, 73);
        viewModel.ViewportZoom = 1.4;
        viewModel.SearchText = "host";
        Assert.False(viewModel.SearchNoMatch);
        Assert.True(viewModel.Nodes.Single(node => node.Id == "program:brutessh").IsDimmed);
        viewModel.SearchText = "no-such-node";
        Assert.True(viewModel.SearchNoMatch);
        viewModel.SearchText = string.Empty;

        viewModel.Refresh([]);

        Assert.Equal("program:brutessh", viewModel.SelectedNode!.Id);
        Assert.Equal(41, viewModel.ViewportLocation.X);
        Assert.Equal(1.4, viewModel.ViewportZoom);
        Assert.NotSame(program, viewModel.SelectedNode);

        var edge = viewModel.Edges.First(edge => edge.TargetNavigation is not null);
        navigated.Clear();
        viewModel.SelectEdgeCommand.Execute(edge);
        Assert.Null(viewModel.SelectedNode);
        Assert.Same(edge, viewModel.SelectedEdge);
        Assert.True(edge.IsSelected);
        Assert.Equal(edge.TargetNavigation, Assert.Single(navigated));
    }

    [Fact]
    public void ViewModel_NodeFilters_HideMatchingNodesAndEdgesAndUpdateCounts()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var viewModel = new UnlockGraphViewModel(workspace, _ => { });
        Assert.Equal(Enum.GetValues<UnlockGraphNodeKind>().Length, viewModel.NodeFilters.Count);
        Assert.All(viewModel.NodeFilters, filter => Assert.True(filter.IsVisible));
        Assert.All(viewModel.Nodes, node => Assert.True(node.IsVisible));
        Assert.All(viewModel.Edges, edge => Assert.True(edge.IsVisible));
        var programFilter = viewModel.NodeFilters.Single(filter => filter.Kind == UnlockGraphNodeKind.Program);
        Assert.True(programFilter.Count > 0);
        var programNode = viewModel.Nodes.First(node => node.Kind == UnlockGraphNodeKind.Program &&
            viewModel.Edges.Any(edge => edge.SourceNode == node));
        viewModel.SelectNodeCommand.Execute(programNode);
        Assert.Same(programNode, viewModel.SelectedNode);

        programFilter.IsVisible = false;

        Assert.Null(viewModel.SelectedNode);
        Assert.All(viewModel.Nodes.Where(node => node.Kind == UnlockGraphNodeKind.Program),
            node => Assert.False(node.IsVisible));
        Assert.All(viewModel.Edges.Where(edge =>
                edge.SourceNode.Kind == UnlockGraphNodeKind.Program ||
                edge.TargetNode.Kind == UnlockGraphNodeKind.Program),
            edge => Assert.False(edge.IsVisible));
        Assert.Contains("visible", viewModel.CountsText, StringComparison.OrdinalIgnoreCase);
        var filterLabel = programFilter.DisplayLabel;
        programFilter.IsVisible = true;
        Assert.Equal(filterLabel, programFilter.DisplayLabel);
        Assert.All(viewModel.Nodes, node => Assert.True(node.IsVisible));
    }

    [Fact]
    public void ViewModel_LayoutVisibleNodes_RepositionsVisibleNodesAndKeepsSessionPositions()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var viewModel = new UnlockGraphViewModel(workspace, _ => { });
        var programFilter = viewModel.NodeFilters.Single(filter => filter.Kind == UnlockGraphNodeKind.Program);
        programFilter.IsVisible = false;
        var hiddenNode = viewModel.Nodes.First(node => node.Kind == UnlockGraphNodeKind.Program);
        var hiddenPosition = hiddenNode.LocationPoint;
        var visibleNode = viewModel.Nodes.First(node => node.Kind == UnlockGraphNodeKind.Unlock && node.IsVisible);
        visibleNode.LocationPoint = new UnlockGraphPoint(visibleNode.X + 400, visibleNode.Y + 300);
        var fitBefore = viewModel.FitRequest;

        viewModel.LayoutCommand.Execute(null);

        Assert.Equal(fitBefore + 1, viewModel.FitRequest);
        Assert.Equal(hiddenPosition, hiddenNode.LocationPoint);
        var projection = UnlockGraphProjector.Project(workspace);
        var visibleIds = viewModel.Nodes.Where(node => node.IsVisible).Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        var visibleProjection = new UnlockGraphProjection(
            projection.Nodes.Where(node => visibleIds.Contains(node.Id)).ToArray(),
            projection.Edges.Where(edge => visibleIds.Contains(edge.SourceId) && visibleIds.Contains(edge.TargetId)).ToArray(),
            []);
        var expected = UnlockGraphLayoutEngine.Compute(visibleProjection);
        foreach (var node in viewModel.Nodes.Where(node => node.IsVisible))
            Assert.Equal(expected.Positions[node.Id], node.LocationPoint);
        var moved = viewModel.Nodes.Single(node => node.Id == visibleNode.Id);
        viewModel.Refresh([]);
        Assert.Equal(moved.LocationPoint, viewModel.Nodes.Single(node => node.Id == moved.Id).LocationPoint);
    }

    [Fact]
    public void Workspace_UnlockGraphNavigation_SelectsOwningContentTypesAndDefinitions()
    {
        using var content = new TemporaryContent();
        var workspace = ContentEditorWorkspaceViewModelFor(content.Path);
        Assert.Equal("narrative.entries", workspace.SelectedContentType!.Registration.Identifier);

        workspace.ShowUnlockGraphCommand.Execute(null);

        Assert.True(workspace.IsUnlockGraphVisible);
        Assert.Null(workspace.SelectedContentType);
        Assert.Null(workspace.SelectedDefinition);

        var programNode = workspace.UnlockGraph.Nodes.Single(node => node.Id == "program:brutessh");
        workspace.UnlockGraph.SelectNodeCommand.Execute(programNode);

        Assert.False(workspace.IsUnlockGraphVisible);
        Assert.Equal("programs.programs", workspace.SelectedContentType!.Registration.Identifier);
        Assert.Equal("brutessh", workspace.SelectedDefinition!.Identity);
        Assert.StartsWith("/programs/", workspace.SelectedPropertyPath, StringComparison.Ordinal);

        workspace.ShowUnlockGraphCommand.Execute(null);
        var ruleNode = workspace.UnlockGraph.Nodes.Single(node => node.Id == "rule:tutorial.status.used");
        workspace.UnlockGraph.SelectNodeCommand.Execute(ruleNode);

        Assert.Equal("eventRules.rules", workspace.SelectedContentType!.Registration.Identifier);
        Assert.Equal("tutorial.status.used", workspace.SelectedDefinition!.Identity);
        Assert.NotNull(workspace.EventRuleEditor);
        Assert.Equal("tutorial.status.used", workspace.EventRuleEditor!.Id);

        workspace.ShowUnlockGraphCommand.Execute(null);
        var journalNode = workspace.UnlockGraph.Nodes.Single(node => node.Id == "journal:journal.host");
        workspace.UnlockGraph.SelectNodeCommand.Execute(journalNode);
        Assert.Equal("narrative.journalGuideEntries", workspace.SelectedContentType!.Registration.Identifier);
        Assert.Equal("journal.host", workspace.SelectedDefinition!.Identity);
    }

    private static ContentEditorWorkspaceViewModel ContentEditorWorkspaceViewModelFor(string directory) =>
        new(ContentPackWorkspace.Load(directory), ContentTypeCatalog.CreateDefault());

    private static ContentJsonObject Unlock(string id, string name) =>
        new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString(id))
            .Set("name", ContentJsonScalar.FromString(name))
            .Set("description", ContentJsonScalar.FromString(name));

    private static string? ReadString(ContentJsonObject obj, string name) =>
        obj.Get(name) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar
            ? scalar.StringValue
            : null;
}
