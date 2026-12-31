using NullByte.Core.Gameplay.Network;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

namespace NullByte.Presentation.Tests.NetworkMap;

public sealed class NetworkMapFilterTests
{
    private static NetworkMapFilter Filter(
        string search = "",
        bool reachable = false,
        bool root = false,
        bool backdoor = false,
        bool portsReady = false,
        NetworkMapSortMode sort = NetworkMapSortMode.Distance) =>
        new(search, reachable, root, backdoor, portsReady, sort);

    private static NetworkMapNodeViewModel Node(
        string hostname,
        int? hops = 1,
        bool root = false,
        bool backdoor = false,
        int opened = 0,
        int required = 0) =>
        new(new ServerId(Guid.NewGuid()), hostname, 0, 0, false, false, root, backdoor, opened, required, hops);

    private static string[] Hostnames(IEnumerable<NetworkMapNodeViewModel> nodes) =>
        nodes.Select(node => node.Hostname).ToArray();

    [Fact]
    public void Apply_SearchIsTrimmedCaseInsensitiveAndMatchesSubstrings()
    {
        var nodes = new[] { Node("alpha"), Node("beta"), Node("Gamma-Alpha") };

        var result = Filter(search: "  ALP ").Apply(nodes);

        Assert.Equal(["alpha", "Gamma-Alpha"], Hostnames(result));
    }

    [Fact]
    public void Apply_ToggleFiltersCombineWithAnd()
    {
        var nodes = new[]
        {
            Node("both", root: true, backdoor: true),
            Node("root-only", root: true),
            Node("backdoor-only", backdoor: true),
            Node("neither"),
        };

        Assert.Equal(["both"], Hostnames(Filter(root: true, backdoor: true).Apply(nodes)));
    }

    [Fact]
    public void Apply_ReachableOnlyExcludesServersWithoutARoute()
    {
        var nodes = new[] { Node("near", hops: 1), Node("lost", hops: null) };

        Assert.Equal(["near"], Hostnames(Filter(reachable: true).Apply(nodes)));
    }

    [Fact]
    public void Apply_PortsReadyRequiresAtLeastOneRequiredPort()
    {
        var nodes = new[] { Node("ready", opened: 2, required: 2), Node("partial", opened: 1, required: 2), Node("none") };

        Assert.Equal(["ready"], Hostnames(Filter(portsReady: true).Apply(nodes)));
    }

    [Fact]
    public void Apply_DistanceSortOrdersByHopsThenNameWithUnreachableLast()
    {
        var nodes = new[] { Node("zed", hops: 1), Node("lost", hops: null), Node("alpha", hops: 2), Node("beta", hops: 1) };

        Assert.Equal(["beta", "zed", "alpha", "lost"], Hostnames(Filter().Apply(nodes)));
    }

    [Fact]
    public void Apply_RootFirstAndPortsReadyFirstBreakTiesByName()
    {
        var nodes = new[]
        {
            Node("c", root: true, opened: 1, required: 1),
            Node("b"),
            Node("a", root: true),
            Node("d", opened: 1, required: 1),
        };

        Assert.Equal(["a", "c", "b", "d"], Hostnames(Filter(sort: NetworkMapSortMode.RootFirst).Apply(nodes)));
        Assert.Equal(["c", "d", "a", "b"], Hostnames(Filter(sort: NetworkMapSortMode.PortsReadyFirst).Apply(nodes)));
    }

    [Fact]
    public void Apply_MostNeighboursSortsByNeighbourCountDescending()
    {
        var hub = Node("hub");
        var leaf = Node("leaf");
        var other = Node("other");
        hub.Neighbours = [leaf, other];
        other.Neighbours = [hub];

        var result = Filter(sort: NetworkMapSortMode.MostNeighbours).Apply([leaf, other, hub]);

        Assert.Equal(["hub", "other", "leaf"], Hostnames(result));
    }

    [Fact]
    public void MatchesSearch_WithoutSearchMatchesEverything()
    {
        Assert.False(Filter().HasSearch);
        Assert.True(Filter().MatchesSearch("anything"));
        Assert.True(Filter(search: "any").MatchesSearch("Anything"));
        Assert.False(Filter(search: "zzz").MatchesSearch("Anything"));
    }
}
