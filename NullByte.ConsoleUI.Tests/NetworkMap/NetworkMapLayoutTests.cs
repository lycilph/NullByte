using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapLayoutTests
{
    [Fact]
    public void Create_PlacesHomeInTheFirstLayer()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var snapshot = Snapshot([home, alpha, beta],
            [(home.Id, alpha.Id), (home.Id, beta.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);
        var homeNode = Assert.Single(layout.Nodes, node => node.IsHome);

        Assert.Equal(0, homeNode.Layer);
        Assert.Equal(0, homeNode.Track);
        Assert.Equal(layout.Nodes.Min(node => node.Layer), homeNode.Layer);
    }

    [Fact]
    public void Create_PullsConnectedServersCloserThanUnrelatedServers()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var gamma = CreateServer("gamma");
        var delta = CreateServer("delta");
        var snapshot = Snapshot(
            [home, alpha, beta, gamma, delta],
            [(home.Id, alpha.Id), (alpha.Id, beta.Id), (beta.Id, gamma.Id)],
            home.Id);

        var layout = NetworkMapLayout.Create(snapshot);
        var nodes = layout.Nodes.ToDictionary(node => node.Id);

        Assert.Equal(1, nodes[alpha.Id].Layer);
        Assert.Equal(2, nodes[beta.Id].Layer);
        Assert.Equal(0, nodes[delta.Id].Layer);
        Assert.NotEqual(nodes[home.Id].Track, nodes[delta.Id].Track);
    }

    [Fact]
    public void Create_KeepsLabelsSeparate()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var servers = Enumerable.Range(0, 14)
            .Select(index => CreateServer($"node-{index:00}"))
            .ToArray();
        var connections = servers.Select(server =>
            new ValueTuple<ServerId, ServerId>(home.Id, server.Id)).ToArray();
        var snapshot = Snapshot([home, .. servers], connections, home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        foreach (var first in layout.Nodes)
        {
            foreach (var second in layout.Nodes)
            {
                if (first.Id == second.Id || first.Y != second.Y)
                    continue;

                var separated = first.X + first.Width + 2 <= second.X ||
                                second.X + second.Width + 2 <= first.X;
                Assert.True(separated,
                    $"Labels overlap: {first.Hostname} and {second.Hostname}.");
            }
        }
    }

    [Fact]
    public void Create_IsDeterministic()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var servers = Enumerable.Range(0, 10)
            .Select(index => CreateServer($"node-{index:00}"))
            .ToArray();
        var snapshot = Snapshot(
            [home, .. servers],
            servers.Select(server => (home.Id, server.Id)).ToArray(),
            home.Id);

        var first = NetworkMapLayout.Create(snapshot);
        var second = NetworkMapLayout.Create(snapshot);

        Assert.Equal(first.Nodes, second.Nodes);
        Assert.Equal(first.Width, second.Width);
        Assert.Equal(first.Height, second.Height);
    }

    [Fact]
    public void Create_PreservesGraphLayersForDisconnectedServers()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var reachable = CreateServer("reachable");
        var isolated = CreateServer("isolated");
        var snapshot = Snapshot([home, reachable, isolated], [(home.Id, reachable.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        Assert.Equal(1, Assert.Single(layout.Nodes, node => node.Id == reachable.Id).Layer);
        var isolatedNode = Assert.Single(layout.Nodes, node => node.Id == isolated.Id);
        Assert.Equal(0, isolatedNode.Layer);
        Assert.NotEqual(Assert.Single(layout.Nodes, node => node.Id == home.Id).Track, isolatedNode.Track);
    }

    [Fact]
    public void Create_RejectsSnapshotWithoutHomeServer()
    {
        var other = CreateServer("other");
        var exception = Assert.Throws<ArgumentException>(() =>
            NetworkMapLayout.Create(Snapshot([other], [], ServerId.New())));

        Assert.Contains("home server", exception.Message, StringComparison.OrdinalIgnoreCase);
    }


    [Fact]
    public void Create_BuildsAHomeRootedSpanningTree()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var gamma = CreateServer("gamma");
        var delta = CreateServer("delta");
        var snapshot = Snapshot(
            [home, alpha, beta, gamma, delta],
            [(home.Id, alpha.Id), (alpha.Id, beta.Id), (home.Id, gamma.Id),
             (gamma.Id, delta.Id), (beta.Id, delta.Id)],
            home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        Assert.Equal(4, layout.TreeConnections!.Count);
        Assert.Equal(layout.Nodes.Count - 1, layout.TreeConnections.Count);
        Assert.Contains(layout.TreeConnections, edge =>
            (edge.FirstServerId == home.Id && edge.SecondServerId == alpha.Id) ||
            (edge.FirstServerId == alpha.Id && edge.SecondServerId == home.Id));
    }

    [Fact]
    public void Create_UsesBarycentreSweepsToReduceLayerCrossings()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var charlie = CreateServer("charlie");
        var zulu = CreateServer("zulu");
        var snapshot = Snapshot(
            [home, alpha, beta, charlie, zulu],
            [(home.Id, alpha.Id), (home.Id, beta.Id),
             (alpha.Id, zulu.Id), (beta.Id, charlie.Id)],
            home.Id);

        var nodes = NetworkMapLayout.Create(snapshot).Nodes.ToDictionary(node => node.Id);

        Assert.True(nodes[alpha.Id].Track < nodes[beta.Id].Track);
        Assert.True(nodes[zulu.Id].Track < nodes[charlie.Id].Track,
            "The next layer should be reordered to align with its parent nodes.");
    }


    [Fact]
    public void Create_DeduplicatesBidirectionalLinksAndIgnoresSelfOrUnknownLinks()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var unknown = ServerId.New();
        var snapshot = new DiscoveredNetworkSnapshot(
            [home, alpha],
            [
                new(home.Id, alpha.Id),
                new(alpha.Id, home.Id),
                new(home.Id, home.Id),
                new(home.Id, unknown)
            ],
            home.Id,
            home.Id);

        var layout = NetworkMapLayout.Create(snapshot);

        Assert.Single(layout.Connections);
        Assert.Single(layout.TreeConnections!);
    }

    private static DiscoveredNetworkServer CreateServer(
        string hostname,
        NetworkServerType type = NetworkServerType.Standard)
        => new(ServerId.New(), hostname, type);

    private static DiscoveredNetworkSnapshot Snapshot(
        IReadOnlyList<DiscoveredNetworkServer> servers,
        IReadOnlyList<(ServerId First, ServerId Second)> connections,
        ServerId homeId)
        => new(
            servers,
            connections.Select(connection =>
                new DiscoveredNetworkConnection(connection.First, connection.Second)).ToArray(),
            homeId,
            servers[0].Id);
}
