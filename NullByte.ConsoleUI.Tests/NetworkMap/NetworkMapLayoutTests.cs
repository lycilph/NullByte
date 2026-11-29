using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapLayoutTests
{
    [Fact]
    public void Create_RootsReachableServersAtHomeAndUsesShortestPathLayers()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var gamma = CreateServer("gamma");
        var snapshot = Snapshot(
            [home, alpha, beta, gamma],
            [(home.Id, alpha.Id), (home.Id, beta.Id), (alpha.Id, gamma.Id), (beta.Id, gamma.Id)],
            home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        Assert.Equal(0, Assert.Single(layout.Nodes, node => node.IsHome).Layer);
        Assert.Equal(1, Assert.Single(layout.Nodes, node => node.Id == alpha.Id).Layer);
        Assert.Equal(1, Assert.Single(layout.Nodes, node => node.Id == beta.Id).Layer);
        Assert.Equal(2, Assert.Single(layout.Nodes, node => node.Id == gamma.Id).Layer);
        Assert.Equal(0, Assert.Single(layout.Nodes, node => node.IsHome).X);
    }

    [Fact]
    public void Create_OrdersNodesDeterministicallyWithinEachLayer()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var zebra = CreateServer("zebra");
        var alpha = CreateServer("alpha");
        var snapshot = Snapshot([home, zebra, alpha], [(home.Id, zebra.Id), (home.Id, alpha.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        var layer = layout.Nodes.Where(node => node.Layer == 1).OrderBy(node => node.Y).Select(node => node.Hostname);
        Assert.Equal(["alpha", "zebra"], layer);
    }

    [Fact]
    public void Create_KeepsDisconnectedDiscoveredServersVisibleInFinalLayer()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var reachable = CreateServer("reachable");
        var isolated = CreateServer("isolated");
        var snapshot = Snapshot([home, reachable, isolated], [(home.Id, reachable.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        Assert.Equal(2, Assert.Single(layout.Nodes, node => node.Id == isolated.Id).Layer);
    }

    [Fact]
    public void Create_RejectsSnapshotWithoutHomeServer()
    {
        var homeId = ServerId.New();
        var other = CreateServer("other");

        var exception = Assert.Throws<ArgumentException>(() =>
            NetworkMapLayout.Create(Snapshot([other], [], homeId)));

        Assert.Contains("home server", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static DiscoveredNetworkServer CreateServer(string hostname, NetworkServerType type = NetworkServerType.Standard)
        => new(ServerId.New(), hostname, type);

    private static DiscoveredNetworkSnapshot Snapshot(
        IReadOnlyList<DiscoveredNetworkServer> servers,
        IReadOnlyList<(ServerId First, ServerId Second)> connections,
        ServerId homeId)
        => new(
            servers,
            connections.Select(connection => new DiscoveredNetworkConnection(connection.First, connection.Second)).ToArray(),
            homeId,
            servers[0].Id);
}
