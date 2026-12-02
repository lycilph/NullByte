using System.Windows;
using NullByte.Content;
using NullByte.ContentEditor;
using NullByte.Core.Narrative;

namespace NullByte.ContentEditor.Tests;

public sealed class ProgressionEditorViewModelTests
{
    [Fact]
    public void LoadDefinition_ArrangesNodesByProgressionRelationships()
    {
        var narrative = NarrativeContentCatalog.Default.Entries.First();
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition(narrative.Id));

        Assert.Equal(new Point(140, 100), Assert.Single(viewModel.Nodes, node => node.Id == "milestone").CurrentLocation);
        Assert.Equal(new Point(460, 100), Assert.Single(viewModel.Nodes, node => node.Id == "capability").CurrentLocation);
        Assert.Equal(new Point(780, 100), Assert.Single(viewModel.Nodes, node => node.Id == "program").CurrentLocation);
        Assert.Equal(new Point(1100, 100), Assert.Single(viewModel.Nodes, node => node.Id == "system").CurrentLocation);
        Assert.Equal(140, Assert.Single(viewModel.Nodes, node => node.Id == narrative.Id).CurrentLocation.X);
    }

    [Fact]
    public void ArrangeCommand_RecalculatesPositionsAfterManualMovement()
    {
        var viewModel = new ProgressionEditorViewModel();
        viewModel.LoadDefinition(CreateDefinition());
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
        Assert.Equal(460, added.CurrentLocation.X);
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
        var relationship = Assert.Single(viewModel.Relationships, item => item.From == "capability");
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
