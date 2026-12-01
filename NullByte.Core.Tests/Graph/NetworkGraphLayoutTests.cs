using NullByte.Core.Graph;

namespace NullByte.Core.Tests.Graph;

public sealed class NetworkGraphLayoutTests
{
    [Fact]
    public void Create_PlacesRootInFirstLayer()
    {
        var result = Layout(
            ["home", "alpha", "beta"],
            [("home", "alpha"), ("home", "beta")]);

        Assert.Equal(0, Position(result, "home").Layer);
        Assert.All(result.Nodes, node => Assert.True(node.Layer >= 0));
    }

    [Fact]
    public void Create_AssignsLayersByBreadthFirstDistance()
    {
        var result = Layout(
            ["home", "alpha", "beta", "gamma", "isolated"],
            [("home", "alpha"), ("alpha", "beta"), ("beta", "gamma")]);

        Assert.Equal(0, Position(result, "home").Layer);
        Assert.Equal(1, Position(result, "alpha").Layer);
        Assert.Equal(2, Position(result, "beta").Layer);
        Assert.Equal(3, Position(result, "gamma").Layer);
        Assert.Equal(0, Position(result, "isolated").Layer);
    }

    [Fact]
    public void Create_UsesBarycentreSweepsToReduceLayerCrossings()
    {
        var result = Layout(
            ["home", "alpha", "beta", "charlie", "zulu"],
            [("home", "alpha"), ("home", "beta"), ("alpha", "zulu"), ("beta", "charlie")]);

        Assert.True(Position(result, "alpha").Track < Position(result, "beta").Track);
        Assert.True(Position(result, "zulu").Track < Position(result, "charlie").Track);
    }

    [Fact]
    public void Create_IsDeterministic()
    {
        var nodes = new[] { "home", "alpha", "beta", "gamma" }
            .Select(id => new NetworkGraphNode(id, id)).ToArray();
        var edges = new[]
        {
            new NetworkGraphConnection("home", "alpha"),
            new NetworkGraphConnection("home", "beta"),
            new NetworkGraphConnection("alpha", "gamma")
        };

        var first = NetworkGraphLayout.Create(nodes, edges, "home");
        var second = NetworkGraphLayout.Create(nodes, edges, "home");

        Assert.Equal(first.Nodes, second.Nodes);
        Assert.Equal(first.Connections, second.Connections);
    }

    [Fact]
    public void Create_DeduplicatesBidirectionalLinksAndIgnoresInvalidLinks()
    {
        var nodes = new[]
        {
            new NetworkGraphNode("home", "home"),
            new NetworkGraphNode("alpha", "alpha")
        };
        var edges = new[]
        {
            new NetworkGraphConnection("home", "alpha"),
            new NetworkGraphConnection("alpha", "home"),
            new NetworkGraphConnection("home", "home"),
            new NetworkGraphConnection("home", "missing")
        };

        var result = NetworkGraphLayout.Create(nodes, edges, "home");

        Assert.Single(result.Connections);
    }

    [Fact]
    public void Create_RejectsMissingRoot()
    {
        var nodes = new[] { new NetworkGraphNode("alpha", "alpha") };

        var exception = Assert.Throws<ArgumentException>(() =>
            NetworkGraphLayout.Create(nodes, [], "home"));

        Assert.Contains("root", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static NetworkGraphLayoutResult Layout(
        IReadOnlyList<string> ids,
        IReadOnlyList<(string From, string To)> edges)
        => NetworkGraphLayout.Create(
            ids.Select(id => new NetworkGraphNode(id, id)).ToArray(),
            edges.Select(edge => new NetworkGraphConnection(edge.From, edge.To)).ToArray(),
            "home");

    private static NetworkGraphPosition Position(NetworkGraphLayoutResult result, string id)
        => Assert.Single(result.Nodes, node => node.NodeId == id);
}
