using NullByte.Core.Domain;
using NullByte.Core.Services;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Services;

public sealed class DiscoveredNetworkSnapshotTests
{
    [Fact]
    public void GetDiscoveredNetwork_IncludesOnlyDiscoveredServersAndTheirConnections()
    {
        var world = CreateWorld(out var home, out var first, out var second, out var undiscovered);

        world.NetworkService.Scan(home.Hostname);

        var snapshot = world.NetworkService.GetDiscoveredNetwork();

        Assert.Equal(
            new[] { "first", "home", "second" },
            snapshot.Servers.Select(server => server.Hostname));
        Assert.Equal(2, snapshot.Connections.Count);
        Assert.All(snapshot.Connections, connection =>
        {
            Assert.Contains(snapshot.Servers, server => server.Id == connection.FirstServerId);
            Assert.Contains(snapshot.Servers, server => server.Id == connection.SecondServerId);
            Assert.DoesNotContain(
                new[] { connection.FirstServerId, connection.SecondServerId },
                id => id == undiscovered.Id);
        });
        Assert.DoesNotContain(snapshot.Servers, server => server.Id == undiscovered.Id);
    }

    [Fact]
    public void GetDiscoveredNetwork_RepresentsEachUndirectedConnectionOnce()
    {
        var world = CreateWorld(out var home, out _, out _, out _);

        world.NetworkService.Scan(home.Hostname);

        var snapshot = world.NetworkService.GetDiscoveredNetwork();

        Assert.Equal(2, snapshot.Connections.Count);
        Assert.Equal(
            snapshot.Connections.Count,
            snapshot.Connections
                .Select(connection => (connection.FirstServerId, connection.SecondServerId))
                .Distinct()
                .Count());
    }

    [Fact]
    public void GetDiscoveredNetwork_IdentifiesHomeCurrentAndCloudServers()
    {
        var home = TestServers.Home();
        var cloud = new Server(
            "cloud-old", 0, 0, 1, 1, 1, 1, 0, 8,
            hasRootAccess: true,
            isCloudServer: true);
        var regular = TestServers.Create("regular");
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            Servers = [home, cloud, regular],
            Connections = [(home.Hostname, cloud.Hostname), (home.Hostname, regular.Hostname)]
        });

        world.NetworkService.Scan(home.Hostname);
        world.NetworkService.Connect(cloud.Hostname);
        world.Network.RenameServer(cloud.Id, "cloud-renamed");

        var snapshot = world.NetworkService.GetDiscoveredNetwork();

        Assert.Equal(home.Id, snapshot.HomeServerId);
        Assert.Equal(cloud.Id, snapshot.CurrentServerId);
        Assert.Equal(NetworkServerType.Home, Assert.Single(snapshot.Servers.Where(server => server.Id == home.Id)).Type);
        Assert.Equal(NetworkServerType.Cloud, Assert.Single(snapshot.Servers.Where(server => server.Id == cloud.Id)).Type);
        Assert.Equal(NetworkServerType.Standard, Assert.Single(snapshot.Servers.Where(server => server.Id == regular.Id)).Type);
        Assert.Contains(snapshot.Servers, server => server.Id == cloud.Id && server.Hostname == "cloud-renamed");
    }

    private static CoreTestWorld CreateWorld(
        out Server home,
        out Server first,
        out Server second,
        out Server undiscovered)
    {
        home = TestServers.Home();
        first = TestServers.Create("first");
        second = TestServers.Create("second");
        undiscovered = TestServers.Create("undiscovered");

        return CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            Servers = [home, first, second, undiscovered],
            Connections =
            [
                (home.Hostname, first.Hostname),
                (home.Hostname, second.Hostname),
                (second.Hostname, undiscovered.Hostname)
            ]
        });
    }
}
