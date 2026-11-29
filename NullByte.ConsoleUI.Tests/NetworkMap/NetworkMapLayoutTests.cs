using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapLayoutTests
{
    [Fact]
    public void Create_PinsHomeAtTheCentreOfTheMap()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var snapshot = Snapshot([home, alpha, beta],
            [(home.Id, alpha.Id), (home.Id, beta.Id)], home.Id);

        var layout = NetworkMapLayout.Create(snapshot);
        var homeNode = Assert.Single(layout.Nodes, node => node.IsHome);

        Assert.Equal(layout.Width / 2.0, homeNode.X + homeNode.Width / 2.0, 1.0);
        Assert.Equal(layout.Height / 2.0, homeNode.Y, 1.0);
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

        var connected = Distance(nodes[alpha.Id], nodes[beta.Id]);
        var unrelated = Distance(nodes[alpha.Id], nodes[delta.Id]);

        Assert.True(connected < unrelated,
            $"Expected connected nodes to be closer: connected={connected}, unrelated={unrelated}.");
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
            edge.FirstServerId == home.Id && edge.SecondServerId == alpha.Id);
    }

    [Fact]
    public void Create_KeepsEachBranchTogetherOnOneSideOfHome()
    {
        var home = CreateServer("home", NetworkServerType.Home);
        var alpha = CreateServer("alpha");
        var beta = CreateServer("beta");
        var gamma = CreateServer("gamma");
        var delta = CreateServer("delta");
        var snapshot = Snapshot(
            [home, alpha, beta, gamma, delta],
            [(home.Id, alpha.Id), (alpha.Id, beta.Id), (home.Id, gamma.Id),
             (gamma.Id, delta.Id)],
            home.Id);

        var layout = NetworkMapLayout.Create(snapshot).Nodes.ToDictionary(node => node.Id);
        var homeCenter = layout[home.Id].X + layout[home.Id].Width / 2.0;

        Assert.True((layout[alpha.Id].X + layout[alpha.Id].Width / 2.0 - homeCenter) *
                    (layout[beta.Id].X + layout[beta.Id].Width / 2.0 - homeCenter) > 0);
        Assert.True((layout[gamma.Id].X + layout[gamma.Id].Width / 2.0 - homeCenter) *
                    (layout[delta.Id].X + layout[delta.Id].Width / 2.0 - homeCenter) > 0);
        Assert.True((layout[alpha.Id].X + layout[alpha.Id].Width / 2.0 - homeCenter) *
                    (layout[gamma.Id].X + layout[gamma.Id].Width / 2.0 - homeCenter) < 0);
    }

    private static double Distance(NetworkMapNode first, NetworkMapNode second)
    {
        var firstX = first.X + first.Width / 2.0;
        var secondX = second.X + second.Width / 2.0;
        var dx = firstX - secondX;
        var dy = first.Y - second.Y;
        return Math.Sqrt(dx * dx + dy * dy);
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
