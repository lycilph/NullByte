using NullByte.Core.Graph;

namespace NullByte.Core.Tests.Graph;

public sealed class ProgressionGraphLayoutTests
{
    [Fact]
    public void Create_AssignsLayersFromDirectedPrimaryRelationships()
    {
        var result = ProgressionGraphLayout.Create(
            [new("milestone", "0"), new("capability", "1"), new("program", "2"), new("system", "3")],
            [new("milestone", "capability"), new("capability", "program"), new("program", "system")]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(0, positions["milestone"].Layer);
        Assert.Equal(1, positions["capability"].Layer);
        Assert.Equal(2, positions["program"].Layer);
        Assert.Equal(3, positions["system"].Layer);
    }

    [Fact]
    public void Create_UsesMultipleRootsAndKeepsDisconnectedNodesInTheGraph()
    {
        var result = ProgressionGraphLayout.Create(
            [new("root-a", "a"), new("root-b", "b"), new("child", "c"), new("isolated", "d")],
            [new("root-a", "child")]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(0, positions["root-a"].Layer);
        Assert.Equal(0, positions["root-b"].Layer);
        Assert.Equal(1, positions["child"].Layer);
        Assert.Equal(0, positions["isolated"].Layer);
        Assert.Equal(4, result.Nodes.Count);
    }

    [Fact]
    public void Create_SecondaryUsesRelationshipDoesNotChangeProgressionLayer()
    {
        var result = ProgressionGraphLayout.Create(
            [new("milestone", "a"), new("capability", "b"), new("system", "c")],
            [new("milestone", "capability"), new("capability", "system", false)]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(0, positions["milestone"].Layer);
        Assert.Equal(1, positions["capability"].Layer);
        Assert.Equal(0, positions["system"].Layer);
    }

    [Fact]
    public void Create_IsDeterministicAndAssignsUniqueTracksWithinEachLayer()
    {
        var nodes = new[] { new ProgressionGraphNode("a", "a"), new ProgressionGraphNode("b", "b"), new ProgressionGraphNode("c", "c") };
        var edges = new[] { new ProgressionGraphConnection("a", "c"), new ProgressionGraphConnection("b", "c") };

        var first = ProgressionGraphLayout.Create(nodes, edges);
        var second = ProgressionGraphLayout.Create(nodes.Reverse().ToArray(), edges.Reverse().ToArray());

        Assert.Equal(first.Nodes, second.Nodes);
        Assert.Equal(first.Nodes.Count, first.Nodes.Select(item => item.NodeId).Distinct().Count());
        Assert.Equal(first.Nodes.Count, first.Nodes.GroupBy(item => item.Layer).Sum(group => group.Select(item => item.Track).Distinct().Count()));
    }

    [Fact]
    public void Create_RejectsDuplicateNodeIds()
    {
        Assert.Throws<ArgumentException>(() => ProgressionGraphLayout.Create(
            [new("same", "a"), new("same", "b")], []));
    }
}
