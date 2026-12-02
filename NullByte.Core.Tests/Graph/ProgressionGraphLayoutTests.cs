using NullByte.Core.Graph;

namespace NullByte.Core.Tests.Graph;

public sealed class ProgressionGraphLayoutTests
{
    [Fact]
    public void Create_KeepsNodesInTheirAssignedSemanticColumns()
    {
        var result = ProgressionGraphLayout.Create(
            [
                new("milestone", 0, "a"), new("narrative", 1, "b"),
                new("capability", 2, "c"), new("program", 2, "d"), new("system", 3, "e")
            ],
            [
                new("milestone", "capability"),
                new("capability", "program"),
                new("program", "system")
            ]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(0, positions["milestone"].Column);
        Assert.Equal(1, positions["narrative"].Column);
        Assert.Equal(2, positions["capability"].Column);
        Assert.Equal(2, positions["program"].Column);
        Assert.Equal(3, positions["system"].Column);
    }

    [Fact]
    public void Create_ReordersNodesToReduceCrossings()
    {
        var result = ProgressionGraphLayout.Create(
            [
                new("source-a", 0, "a"), new("source-b", 0, "b"),
                new("target-a", 1, "a"), new("target-b", 1, "b")
            ],
            [new("source-a", "target-b"), new("source-b", "target-a")]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.True(positions["target-b"].Track < positions["target-a"].Track);
    }

    [Fact]
    public void Create_UsesConnectionsThatSkipColumnsWhenOrderingNodes()
    {
        var result = ProgressionGraphLayout.Create(
            [
                new("capability-a", 2, "a"), new("capability-b", 2, "b"),
                new("system-a", 3, "a"), new("system-b", 3, "b"),
                new("milestone", 0, "m"), new("narrative", 1, "n")
            ],
            [
                new("capability-a", "system-b"),
                new("capability-b", "system-a"),
                new("milestone", "narrative")
            ]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(2, positions["capability-a"].Column);
        Assert.Equal(3, positions["system-b"].Column);
        Assert.True(positions["system-b"].Track < positions["system-a"].Track);
    }

    [Fact]
    public void Create_LeavesVerticalGapsWhenTheyShortenConnections()
    {
        var result = ProgressionGraphLayout.Create(
            [
                new("source-a", 0, "a"), new("source-b", 0, "b"),
                new("source-c", 0, "c"), new("source-d", 0, "d"),
                new("target-a", 1, "a"), new("target-middle", 1, "b"), new("target-d", 1, "c")
            ],
            [
                new("source-a", "target-a"),
                new("source-d", "target-d")
            ]);
        var positions = result.Nodes.ToDictionary(item => item.NodeId);

        Assert.Equal(0, positions["target-a"].Track);
        Assert.True(positions["target-d"].Track - positions["target-middle"].Track > 1);
        Assert.True(positions["target-d"].Track - positions["target-middle"].Track > 1);
    }

    [Fact]
    public void Create_MaintainsMinimumSpacingBetweenNodesInEachColumn()
    {
        var result = ProgressionGraphLayout.Create(
            [
                new("source-a", 0, "a"), new("source-b", 0, "b"), new("source-c", 0, "c"),
                new("target-a", 1, "a"), new("target-b", 1, "b"), new("target-c", 1, "c")
            ],
            [
                new("source-a", "target-c"),
                new("source-b", "target-b"),
                new("source-c", "target-a")
            ]);

        foreach (var column in result.Nodes.GroupBy(item => item.Column))
        {
            var tracks = column.Select(item => item.Track).Order().ToArray();
            for (var index = 1; index < tracks.Length; index++)
                Assert.True(tracks[index] - tracks[index - 1] >= 1);
        }
    }

    [Fact]
    public void Create_IsDeterministicAndKeepsDisconnectedNodes()
    {
        var nodes = new[]
        {
            new ProgressionGraphNode("a", 0, "a"),
            new ProgressionGraphNode("b", 0, "b"),
            new ProgressionGraphNode("c", 1, "c"),
            new ProgressionGraphNode("isolated", 2, "z")
        };
        var edges = new[] { new ProgressionGraphConnection("a", "c"), new ProgressionGraphConnection("b", "c") };

        var first = ProgressionGraphLayout.Create(nodes, edges);
        var second = ProgressionGraphLayout.Create(nodes.Reverse().ToArray(), edges.Reverse().ToArray());

        Assert.Equal(first.Nodes, second.Nodes);
        Assert.Equal(4, first.Nodes.Count);
        Assert.Equal(first.Nodes.Count, first.Nodes.Select(item => item.NodeId).Distinct().Count());
        Assert.All(first.Nodes, item => Assert.True(item.Column >= 0 && item.Track >= 0));
    }

    [Fact]
    public void Create_RejectsDuplicateNodeIds()
    {
        Assert.Throws<ArgumentException>(() => ProgressionGraphLayout.Create(
            [new("same", 0, "a"), new("same", 1, "b")], []));
    }
}