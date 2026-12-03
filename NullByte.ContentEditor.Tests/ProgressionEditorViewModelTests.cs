using System.Windows;
using NullByte.Content;
using NullByte.ContentEditor;
using NullByte.Core.Narrative;

namespace NullByte.ContentEditor.Tests;

public sealed class ProgressionEditorViewModelTests
{
    [Fact]
    public void LoadDefinition_UsesFixedSemanticColumns()
    {
        var narrative = new NarrativeEntry("test.event", NarrativeAct.Initialization, "test.milestone", "Test event");
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(narrative.Id), [narrative]);

        Assert.Equal(new Point(140, 100), Assert.Single(viewModel.Nodes, node => node.Id == "milestone").CurrentLocation);
        Assert.Equal(1040, Assert.Single(viewModel.Nodes, node => node.Id == "capability").CurrentLocation.X);
        Assert.Equal(1040, Assert.Single(viewModel.Nodes, node => node.Id == "program").CurrentLocation.X);
        Assert.Equal(1490, Assert.Single(viewModel.Nodes, node => node.Id == "system").CurrentLocation.X);
        Assert.Equal(590, Assert.Single(viewModel.Nodes, node => node.Id == narrative.Id).CurrentLocation.X);
    }



    [Fact]
    public void LoadDefinition_BuildsInitialListGroupedByNodeType()
    {
        var narrative = new NarrativeEntry("test.event", NarrativeAct.Initialization, "test.milestone", "Test event");
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(narrative.Id), [narrative]);

        var root = Assert.Single(viewModel.ListColumns);
        Assert.Equal("All progression", root.Title);
        Assert.Equal(
            new[] { "Milestones", "Narrative events", "Capabilities", "Programs", "Systems" },
            root.Groups.Select(group => group.Title));
        Assert.Equal("milestone", Assert.Single(root.Groups[0].Nodes).Id);
        Assert.NotEmpty(root.Groups[1].Nodes);
    }

    [Fact]
    public void SelectingListNode_ShowsOnlyDirectDependentsAndImplicitNarrativeAssociation()
    {
        var narrative = new NarrativeEntry(
            "test.event",
            NarrativeAct.Initialization,
            "test.milestone",
            "Test event");
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(narrative.Id), [narrative]);

        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        viewModel.SelectListNode(0, milestone);

        Assert.Equal(2, viewModel.ListColumns.Count);
        Assert.Equal(new[] { "capability", narrative.Id },
            viewModel.ListColumns[1].Groups.Single().Nodes.Select(node => node.Id).Order().ToArray());
        Assert.Same(milestone, viewModel.SelectedNode);
    }

    [Fact]
    public void SelectingDependentNode_ShowsOnlyItsDirectDependents()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        var capability = Assert.Single(viewModel.Nodes, node => node.Id == "capability");
        var program = Assert.Single(viewModel.Nodes, node => node.Id == "program");

        viewModel.SelectListNode(0, milestone);
        viewModel.SelectListNode(1, capability);

        Assert.Equal(3, viewModel.ListColumns.Count);
        Assert.Equal(new[] { "program", "system" },
            viewModel.ListColumns[2].Groups.Single().Nodes.Select(node => node.Id).Order().ToArray());

        viewModel.SelectListNode(2, program);
        Assert.Equal(4, viewModel.ListColumns.Count);
        Assert.Equal("system", Assert.Single(viewModel.ListColumns[3].Groups.Single().Nodes).Id);
    }

    [Fact]
    public void EditingRelationship_RebuildsDependentsForSelectedNode()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        var capability = Assert.Single(viewModel.Nodes, node => node.Id == "capability");

        viewModel.SelectListNode(0, milestone);
        viewModel.SelectListNode(1, capability);

        var relationship = Assert.Single(viewModel.Relationships,
            item => item.From == "capability" && item.To == "program");
        relationship.To = "milestone";

        Assert.Equal(new[] { "system" },
            viewModel.ListColumns[2].Groups.Single().Nodes.Select(node => node.Id).ToArray());
    }

    [Fact]
    public void SelectingEarlierListNode_ReplacesAllColumnsToItsRight()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        var capability = Assert.Single(viewModel.Nodes, node => node.Id == "capability");
        var program = Assert.Single(viewModel.Nodes, node => node.Id == "program");

        viewModel.SelectListNode(0, milestone);
        viewModel.SelectListNode(1, capability);
        viewModel.SelectListNode(2, program);
        viewModel.SelectListNode(0, milestone);

        Assert.Equal(2, viewModel.ListColumns.Count);
        Assert.Same(milestone, viewModel.SelectedNode);
    }

    [Fact]
    public void SelectingTerminalNode_ShowsAnEmptyDependentColumn()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var system = Assert.Single(viewModel.Nodes, node => node.Id == "system");

        viewModel.SelectListNode(0, system);

        Assert.Equal(2, viewModel.ListColumns.Count);
        Assert.Empty(viewModel.ListColumns[1].Groups.Single().Nodes);
    }

    [Fact]
    public void AddNodeCommand_UpdatesListAndSelectsNewNode()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());

        viewModel.AddCapabilityCommand.Execute(null);

        var added = Assert.Single(viewModel.Nodes, node => node.Name == "New capability");
        Assert.Same(added, viewModel.SelectedNode);
        Assert.True(added.IsSelected);
        Assert.Contains(added, viewModel.ListColumns[0].Groups
            .Single(group => group.Title == "Capabilities").Nodes);
    }

    [Fact]
    public void SelectingNode_HighlightsDirectlyConnectedNodes()
    {
        var narrative = new NarrativeEntry("test.event", NarrativeAct.Initialization, "test.milestone", "Test event");
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(narrative.Id), [narrative]);

        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        var capability = Assert.Single(viewModel.Nodes, node => node.Id == "capability");
        var program = Assert.Single(viewModel.Nodes, node => node.Id == "program");
        var system = Assert.Single(viewModel.Nodes, node => node.Id == "system");
        var narrativeNode = Assert.Single(viewModel.Nodes, node => node.Id == narrative.Id);

        milestone.IsSelected = true;

        Assert.False(milestone.IsConnectedToSelected);
        Assert.True(capability.IsConnectedToSelected);
        Assert.True(narrativeNode.IsConnectedToSelected);
        Assert.False(program.IsConnectedToSelected);
        Assert.False(system.IsConnectedToSelected);

        capability.IsSelected = true;

        Assert.True(milestone.IsConnectedToSelected);
        Assert.False(narrativeNode.IsConnectedToSelected);
        Assert.False(capability.IsConnectedToSelected);
        Assert.True(program.IsConnectedToSelected);
        Assert.True(system.IsConnectedToSelected);
    }

    [Fact]
    public void ArrangeCommand_RecalculatesPositionsAfterManualMovement()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(), []);
        var milestone = Assert.Single(viewModel.Nodes, node => node.Id == "milestone");
        milestone.CurrentLocation = new Point(999, 888);

        viewModel.ArrangeCommand.Execute(null);

        Assert.Equal(new Point(140, 100), milestone.CurrentLocation);
    }

    [Fact]
    public void AddNodeCommand_PlacesNewNodeWithoutMovingExistingNodes()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var positions = viewModel.Nodes.ToDictionary(node => node.Id, node => node.CurrentLocation);

        viewModel.AddCapabilityCommand.Execute(null);

        Assert.All(viewModel.Nodes.Where(node => positions.ContainsKey(node.Id)),
            node => Assert.Equal(positions[node.Id], node.CurrentLocation));
        var added = Assert.Single(viewModel.Nodes, node => node.Name == "New capability");
        Assert.Equal(1040, added.CurrentLocation.X);
        Assert.True(added.CurrentLocation.Y > positions.Values.Max(point => point.Y));
    }

    [Fact]
    public void EditingNodeAndRelationshipProperties_DoesNotRearrangeGraph()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
        var positions = viewModel.Nodes.ToDictionary(node => node.Id, node => node.CurrentLocation);
        var capability = Assert.Single(viewModel.Nodes, node => node.Id == "capability");
        capability.Name = "Renamed capability";
        var relationship = Assert.Single(viewModel.Relationships,
            item => item.From == "capability" && item.To == "program");
        relationship.Kind = ProgressionRelationshipKind.Uses;

        Assert.All(viewModel.Nodes, node => Assert.Equal(positions[node.Id], node.CurrentLocation));
    }

    private static ProgressionContentDefinition CreateDefinition(string? narrativeEntryId = null) => new()
    {
        Milestones =
        [
            new ProgressionMilestoneDefinition
            {
                Id = "milestone", Name = "Milestone", SortOrder = 10,
                NarrativeEntryId = narrativeEntryId ?? string.Empty
            }
        ],
        Capabilities = [new ProgressionCapabilityDefinition { Id = "capability", Name = "Capability" }],
        Programs = [new ProgressionProgramDefinition { Id = "program", Name = "Program" }],
        Systems = [new ProgressionSystemDefinition { Id = "system", Name = "System" }],
        Relationships =
        [
            new ProgressionRelationshipDefinition { From = "milestone", To = "capability", Kind = ProgressionRelationshipKind.Grants },
            new ProgressionRelationshipDefinition { From = "capability", To = "program", Kind = ProgressionRelationshipKind.Requires },
            new ProgressionRelationshipDefinition { From = "program", To = "system", Kind = ProgressionRelationshipKind.Unlocks },
            new ProgressionRelationshipDefinition { From = "capability", To = "system", Kind = ProgressionRelationshipKind.Uses }
        ]
    };
}