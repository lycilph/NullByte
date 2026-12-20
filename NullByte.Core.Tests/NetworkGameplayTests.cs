using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class NetworkGameplayTests
{
    private static GameEngine CreateConnectedEngine(string target = "n00dles")
    {
        var engine = TestGame.CreateUnlockedEngine();
        Assert.True(engine.ExecuteCommand(new ScanCommand(), Actor.Terminal).IsSuccess);
        var connect = engine.ExecuteCommand(new ConnectCommand(target), Actor.Terminal);
        Assert.True(connect.IsSuccess);
        engine.Commit();
        return engine;
    }

    [Fact]
    public void ScanCommand_FromHome_DiscoversNeighborsAndEmitsEvent()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal("home", result.Value!.CurrentServer);
        Assert.Equal(["campus-wifi", "kiosk-04", "n00dles"], result.Value.Neighbors);
        Assert.Equal(["campus-wifi", "kiosk-04", "n00dles"], result.Value.NewlyDiscovered);

        var publication = engine.Commit();
        var discovered = Assert.IsType<ServersDiscovered>(Assert.Single(publication.Events));
        Assert.Equal(["campus-wifi", "kiosk-04", "n00dles"], discovered.Servers);
    }

    [Fact]
    public void ScanCommand_RepeatedScan_ReportsNeighborsWithoutDuplicateEvent()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal(["campus-wifi", "kiosk-04", "n00dles"], result.Value!.Neighbors);
        Assert.Empty(result.Value.NewlyDiscovered);
        Assert.Empty(engine.Commit().Events);
    }

    [Theory]
    [InlineData("", "invalid-target")]
    [InlineData("nowhere", "server-not-found")]
    public void ConnectCommand_InvalidHostname_IsRejected(string hostname, string expectedCode)
    {
        var engine = TestGame.CreateUnlockedEngine();

        var result = engine.ExecuteCommand(new ConnectCommand(hostname), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.RejectionCode);
    }

    [Fact]
    public void ConnectCommand_UndiscoveredServer_IsRejected()
    {
        var engine = TestGame.CreateUnlockedEngine();

        var result = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("server-not-discovered", result.RejectionCode);
    }

    [Fact]
    public void ConnectCommand_DiscoveredNonAdjacentServer_IsRejected()
    {
        var engine = TestGame.CreateUnlockedEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();
        engine.ExecuteCommand(new HomeCommand(), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new ConnectCommand("foodnstuff"), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("server-not-adjacent", result.RejectionCode);
    }

    [Fact]
    public void ConnectCommand_CurrentServer_IsRejected()
    {
        var engine = TestGame.CreateUnlockedEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);

        var result = engine.ExecuteCommand(new ConnectCommand("home"), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("already-connected", result.RejectionCode);
    }

    [Fact]
    public void ConnectCommand_DiscoveredAdjacentServer_ChangesLocationResetsDirectoryAndEmitsEvent()
    {
        var engine = TestGame.CreateUnlockedEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal("n00dles", result.Value);
        var publication = engine.Commit();
        Assert.Equal("n00dles", publication.View.Player.CurrentServer);
        Assert.Equal(string.Empty, publication.View.Player.CurrentDirectory);
        var connected = Assert.IsType<ServerConnected>(Assert.Single(publication.Events));
        Assert.Equal("n00dles", connected.Hostname);
        Assert.Equal("home", connected.PreviousHostname);
    }

    [Fact]
    public void HomeCommand_FromRemoteServer_ReturnsHomeAndEmitsEvent()
    {
        var engine = CreateConnectedEngine();

        var result = engine.ExecuteCommand(new HomeCommand(), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal("home", result.Value);
        var publication = engine.Commit();
        Assert.Equal("home", publication.View.Player.CurrentServer);
        var connected = Assert.IsType<ServerConnected>(Assert.Single(publication.Events));
        Assert.Equal("home", connected.Hostname);
        Assert.Equal("n00dles", connected.PreviousHostname);
    }

    [Fact]
    public void GetNetworkOverviewQuery_ReturnsDiscoveredServersWithDiscoveredConnections()
    {
        var engine = TestGame.CreateUnlockedEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var overview = engine.ExecuteQuery(new GetNetworkOverviewQuery());

        Assert.Equal(5, overview.DiscoveredServerCount);
        Assert.Equal(["campus-wifi", "foodnstuff", "home", "kiosk-04", "n00dles"], overview.Servers.Select(server => server.Hostname));
        var n00dles = overview.Servers.Single(server => server.Hostname == "n00dles");
        Assert.True(n00dles.IsCurrent);
        Assert.Equal(["foodnstuff", "home"], n00dles.ConnectedDiscoveredServers);
    }

    [Fact]
    public void GetServerDetailsQuery_UndiscoveredServer_ReturnsNull()
    {
        var engine = TestGame.CreateEngine();

        Assert.Null(engine.ExecuteQuery(new GetServerDetailsQuery("n00dles")));
        Assert.Null(engine.ExecuteQuery(new GetServerDetailsQuery("missing")));
    }

    [Fact]
    public void GetServerDetailsQuery_DiscoveredServer_ReturnsDefinitionAndState()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var details = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"));

        Assert.NotNull(details);
        Assert.Equal("n00dles", details.Hostname);
        Assert.Equal(25_000m, details.Money);
        Assert.Equal(50_000m, details.MaximumMoney);
        Assert.Equal(3d, details.Security);
        Assert.Equal(2d, details.MinimumSecurity);
        Assert.Equal(3d, details.BaseDifficulty);
        Assert.Equal(1, details.RequiredHackingLevel);
        Assert.Equal(28d, details.GrowthParameter);
        Assert.Equal(4d, details.RamGb);
        Assert.False(details.IsCurrent);
        Assert.Equal(["home"], details.ConnectedDiscoveredServers);
    }

    [Fact]
    public void GetPlayerProfileQuery_ReturnsLocationAndDiscoveredServers()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var profile = engine.ExecuteQuery(new GetPlayerProfileQuery());

        Assert.Equal(0m, profile.Money);
        Assert.Equal("home", profile.HomeServer);
        Assert.Equal("home", profile.CurrentServer);
        Assert.Equal(string.Empty, profile.CurrentDirectory);
        Assert.Equal(1, profile.HackingLevel);
        Assert.Equal(0d, profile.HackingExperience);
        Assert.Equal(["campus-wifi", "home", "kiosk-04", "n00dles"], profile.DiscoveredServers);
    }
}
