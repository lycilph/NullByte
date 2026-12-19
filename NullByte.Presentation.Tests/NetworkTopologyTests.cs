using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class NetworkTopologyTests
{
    private static NetworkServerSummaryView Server(Guid id, string hostname, params Guid[] links) =>
        new(id, hostname, [.. links]);

    [Fact]
    public void Create_SymmetrisesLinks_AndIgnoresSelfAndUndiscoveredLinks()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var undiscovered = Guid.NewGuid();

        var topology = NetworkTopology.Create([Server(a, "a", b, a, undiscovered), Server(b, "b")]);

        Assert.Equal(new[] { b }, topology.NeighbourIds(a).ToArray());
        Assert.Equal(new[] { a }, topology.NeighbourIds(b).ToArray());
    }

    [Fact]
    public void ShortestPaths_ReportHopsAndPaths_AndNothingForUnreachableServers()
    {
        var home = Guid.NewGuid();
        var middle = Guid.NewGuid();
        var far = Guid.NewGuid();
        var island = Guid.NewGuid();
        var topology = NetworkTopology.Create(
            [Server(home, "home", middle), Server(middle, "middle", far), Server(far, "far"), Server(island, "island")]);

        var paths = topology.ShortestPathsFrom(home);

        Assert.Equal(0, paths.HopsTo(home));
        Assert.Equal(2, paths.HopsTo(far));
        Assert.Null(paths.HopsTo(island));
        Assert.Equal(new[] { home, middle, far }, paths.PathTo(far).ToArray());
        Assert.Equal(new[] { home }, paths.PathTo(home).ToArray());
        Assert.Empty(paths.PathTo(island));
    }

    [Fact]
    public void ShortestPaths_WithEqualLengthRoutes_PrefersTheAlphabeticallyFirstPredecessor()
    {
        var root = Guid.NewGuid();
        var alpha = Guid.NewGuid();
        var beta = Guid.NewGuid();
        var leaf = Guid.NewGuid();
        var topology = NetworkTopology.Create(
            [Server(root, "root", beta, alpha), Server(alpha, "alpha", leaf), Server(beta, "beta", leaf), Server(leaf, "leaf")]);

        var path = topology.ShortestPathsFrom(root).PathTo(leaf);

        Assert.Equal(new[] { root, alpha, leaf }, path.ToArray());
    }

    [Fact]
    public void ComputeLayout_PlacesServersByDepth_AndUnreachableServersInTheTray()
    {
        var home = Guid.NewGuid();
        var middle = Guid.NewGuid();
        var far = Guid.NewGuid();
        var island = Guid.NewGuid();
        var topology = NetworkTopology.Create(
            [Server(home, "home", middle), Server(middle, "middle", far), Server(far, "far"), Server(island, "island")]);

        var layout = topology.ComputeLayout(home, new Dictionary<Guid, int>());

        Assert.Equal(0, layout.LayerById[home]);
        Assert.Equal(1, layout.LayerById[middle]);
        Assert.Equal(2, layout.LayerById[far]);
        Assert.Equal(-1, layout.LayerById[island]);
        Assert.True(layout.Positions[home].X < layout.Positions[middle].X);
        Assert.True(layout.Positions[middle].X < layout.Positions[far].X);
        Assert.True(layout.Tray.Width > 0);
        Assert.True(layout.Positions[island].Y >= layout.Tray.Y);
        Assert.False(layout.Ranks.ContainsKey(island));
    }

    [Fact]
    public void ComputeLayout_WithEveryServerReachable_HasNoTray()
    {
        var home = Guid.NewGuid();
        var other = Guid.NewGuid();
        var topology = NetworkTopology.Create([Server(home, "home", other), Server(other, "other")]);

        var layout = topology.ComputeLayout(home, new Dictionary<Guid, int>());

        Assert.Equal(0, layout.Tray.Width);
    }

    [Fact]
    public void ComputeLayout_KeepsPreviousRanksWithinALayer()
    {
        var home = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var topology = NetworkTopology.Create(
            [Server(home, "home", first, second), Server(first, "a-leaf"), Server(second, "b-leaf")]);

        var byHostname = topology.ComputeLayout(home, new Dictionary<Guid, int>());
        var reranked = topology.ComputeLayout(home, new Dictionary<Guid, int> { [second] = 0, [first] = 1 });

        Assert.True(byHostname.Positions[first].Y < byHostname.Positions[second].Y);
        Assert.True(reranked.Positions[second].Y < reranked.Positions[first].Y);
    }

    [Fact]
    public void ComputeLayout_FedItsOwnRanks_DoesNotMoveAnything_AndLeavesTheInputUntouched()
    {
        var home = Guid.NewGuid();
        var ids = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        var topology = NetworkTopology.Create(
        [
            Server(home, "home", ids[0], ids[1], ids[2]),
            Server(ids[0], "n0", ids[3]),
            Server(ids[1], "n1", ids[3], ids[4]),
            Server(ids[2], "n2", ids[4]),
            Server(ids[3], "n3"),
            Server(ids[4], "n4"),
        ]);
        var empty = new Dictionary<Guid, int>();

        var first = topology.ComputeLayout(home, empty);
        var second = topology.ComputeLayout(home, first.Ranks.ToDictionary(pair => pair.Key, pair => pair.Value));

        Assert.Empty(empty);
        Assert.Equal(first.Positions.OrderBy(pair => pair.Key), second.Positions.OrderBy(pair => pair.Key));
    }
}
