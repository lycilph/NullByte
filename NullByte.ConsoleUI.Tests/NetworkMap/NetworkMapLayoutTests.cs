using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapLayoutTests
{
    [Fact]
    public void Create_PlacesHomeAtTheCentreAndDirectNeighborsOnFirstRing()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var gamma = CreateServer("gamma");
        var snapshot = Snapshot([home, alpha, beta, gamma],
            [(home.Id, alpha.Id), (home.Id, beta.Id), (alpha.Id, gamma.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);
        var homeNode = Assert.Single(layout.Nodes, node => node.IsHome);

        Assert.Equal(0, homeNode.Layer);
        Assert.Equal(1, Assert.Single(layout.Nodes, node => node.Id == alpha.Id).Layer);
        Assert.Equal(1, Assert.Single(layout.Nodes, node => node.Id == beta.Id).Layer);
        Assert.Equal(2, Assert.Single(layout.Nodes, node => node.Id == gamma.Id).Layer);
        Assert.True(homeNode.X > 0);
        Assert.True(homeNode.Y > 0);
    }

    [Fact]
    public void Create_OrdersNodesDeterministicallyWithinEachRing()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var zebra = CreateServer("zebra");
        var alpha = CreateServer("alpha");
        var snapshot = Snapshot([home, zebra, alpha],
            [(home.Id, zebra.Id), (home.Id, alpha.Id)], home.Id);

        var first = NetworkMapLayout.Create(snapshot);
        var second = NetworkMapLayout.Create(snapshot);

        Assert.Equal(first.Nodes, second.Nodes);
        Assert.Equal(
            first.Nodes.Where(node => node.Layer == 1).OrderBy(node => node.X).Select(node => node.Hostname),
            second.Nodes.Where(node => node.Layer == 1).OrderBy(node => node.X).Select(node => node.Hostname));
    }

    [Fact]
    public void Create_KeepsDisconnectedDiscoveredServersOnAnOuterRing()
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
        var other = CreateServer("other");
        var exception = Assert.Throws<ArgumentException>(() =>
            NetworkMapLayout.Create(Snapshot([other], [], ServerId.New())));
        Assert.Contains("home server", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static DiscoveredNetworkServer CreateServer(string hostname, NetworkServerType type = NetworkServerType.Standard)
        => new(ServerId.New(), hostname, type);

    private static DiscoveredNetworkSnapshot Snapshot(
        IReadOnlyList<DiscoveredNetworkServer> servers,
        IReadOnlyList<(ServerId First, ServerId Second)> connections,
        ServerId homeId)
        => new(servers,
            connections.Select(connection => new DiscoveredNetworkConnection(connection.First, connection.Second)).ToArray(),
            homeId, servers[0].Id);
}
