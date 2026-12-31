using NullByte.Core.Gameplay.Network;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

namespace NullByte.Presentation.Tests.NetworkMap;

public sealed class NetworkTopologyTests
{
    private static NetworkServerSummaryQueryResult Server(ServerId id, string hostname, params string[] links) =>
        new(id, hostname, [.. links], false);

    private static ServerId Id() => new(Guid.NewGuid());

    [Fact]
    public void Create_SymmetrisesLinks_AndIgnoresSelfAndUndiscoveredLinks()
    {
        var a = Id();
        var b = Id();
        var topology = NetworkTopology.Create(
            [Server(a, "a", "b", "a", "missing"), Server(b, "b")]);

        Assert.Equal([b], topology.NeighbourIds(a).ToArray());
        Assert.Equal([a], topology.NeighbourIds(b).ToArray());
    }

    [Fact]
    public void ShortestPaths_ReportHopsAndPaths_AndNothingForUnreachableServers()
    {
        var home = Id();
        var middle = Id();
        var far = Id();
        var island = Id();
        var topology = NetworkTopology.Create(
            [Server(home, "home", "middle"), Server(middle, "middle", "far"), Server(far, "far"), Server(island, "island")]);

        var paths = topology.ShortestPathsFrom(home);

        Assert.Equal(0, paths.HopsTo(home));
        Assert.Equal(2, paths.HopsTo(far));
        Assert.Null(paths.HopsTo(island));
        Assert.Equal([home, middle, far], paths.PathTo(far).ToArray());
        Assert.Equal([home], paths.PathTo(home).ToArray());
        Assert.Empty(paths.PathTo(island));
    }

    [Fact]
    public void ShortestPaths_WithEqualLengthRoutes_PrefersTheAlphabeticallyFirstPredecessor()
    {
        var root = Id();
        var alpha = Id();
        var beta = Id();
        var leaf = Id();
        var topology = NetworkTopology.Create(
            [Server(root, "root", "beta", "alpha"), Server(alpha, "alpha", "leaf"), Server(beta, "beta", "leaf"), Server(leaf, "leaf")]);

        var path = topology.ShortestPathsFrom(root).PathTo(leaf);

        Assert.Equal([root, alpha, leaf], path.ToArray());
    }

    [Fact]
    public void ComputeLayout_PlacesServersByDepth_AndUnreachableServersInTheTray()
    {
        var home = Id();
        var middle = Id();
        var far = Id();
        var island = Id();
        var topology = NetworkTopology.Create(
            [Server(home, "home", "middle"), Server(middle, "middle", "far"), Server(far, "far"), Server(island, "island")]);

        var layout = topology.ComputeLayout(home, new Dictionary<ServerId, int>());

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
        var home = Id();
        var other = Id();
        var topology = NetworkTopology.Create([Server(home, "home", "other"), Server(other, "other")]);

        var layout = topology.ComputeLayout(home, new Dictionary<ServerId, int>());

        Assert.Equal(0, layout.Tray.Width);
    }

    [Fact]
    public void ComputeLayout_KeepsPreviousRanksWithinALayer()
    {
        var home = Id();
        var first = Id();
        var second = Id();
        var topology = NetworkTopology.Create(
            [Server(home, "home", "a-leaf", "b-leaf"), Server(first, "a-leaf"), Server(second, "b-leaf")]);

        var byHostname = topology.ComputeLayout(home, new Dictionary<ServerId, int>());
        var reranked = topology.ComputeLayout(home, new Dictionary<ServerId, int> { [second] = 0, [first] = 1 });

        Assert.True(byHostname.Positions[first].Y < byHostname.Positions[second].Y);
        Assert.True(reranked.Positions[second].Y < reranked.Positions[first].Y);
    }

    [Fact]
    public void ComputeLayout_FedItsOwnRanks_DoesNotMoveAnything_AndLeavesTheInputUntouched()
    {
        var home = Id();
        var ids = Enumerable.Range(0, 5).Select(_ => Id()).ToArray();
        var topology = NetworkTopology.Create(
        [
            Server(home, "home", "n0", "n1", "n2"),
            Server(ids[0], "n0", "n3"),
            Server(ids[1], "n1", "n3", "n4"),
            Server(ids[2], "n2", "n4"),
            Server(ids[3], "n3"),
            Server(ids[4], "n4"),
        ]);
        var empty = new Dictionary<ServerId, int>();

        var first = topology.ComputeLayout(home, empty);
        var second = topology.ComputeLayout(home, first.Ranks.ToDictionary(pair => pair.Key, pair => pair.Value));

        Assert.Empty(empty);
        Assert.Equal(first.Positions.OrderBy(pair => pair.Key.Value), second.Positions.OrderBy(pair => pair.Key.Value));
    }
}
