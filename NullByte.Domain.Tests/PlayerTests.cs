using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Tests.Infrastructure;

namespace NullByte.Domain.Tests;

public sealed class PlayerTests
{
    [Fact]
    public void Constructor_NegativeMoney_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Player(-1));
    }

    [Fact]
    public void Constructor_HomeServer_SetsHomeAndCurrentServerAndDiscoversHome()
    {
        var home = DomainFactory.CreateServer("home");
        var player = new Player(10, home.Id);

        Assert.Equal(home.Id, player.HomeServerId);
        Assert.Equal(home.Id, player.CurrentServerId);
        Assert.True(player.HasDiscoveredServer(home.Id));
        Assert.Single(player.DiscoveredServerIds);
    }

    [Fact]
    public void DiscoverServer_AlreadyDiscoveredServer_ReturnsFalse()
    {
        var home = DomainFactory.CreateServer("home");
        var player = new Player(0, home.Id);

        var discovered = player.DiscoverServer(home.Id);

        Assert.False(discovered);
        Assert.Single(player.DiscoveredServerIds);
    }

    [Fact]
    public void ConnectToServer_UndiscoveredServer_ThrowsAndLeavesCurrentServerUnchanged()
    {
        var home = DomainFactory.CreateServer("home");
        var target = DomainFactory.CreateServer("target");
        var player = new Player(0, home.Id);

        Assert.Throws<InvalidOperationException>(() => player.ConnectToServer(target.Id));
        Assert.Equal(home.Id, player.CurrentServerId);
    }

    [Fact]
    public void ReturnHome_AfterConnectingToDiscoveredServer_RestoresHomeLocation()
    {
        var home = DomainFactory.CreateServer("home");
        var target = DomainFactory.CreateServer("target");
        var player = new Player(0, home.Id);
        player.DiscoverServer(target.Id);
        player.ConnectToServer(target.Id);

        player.ReturnHome();

        Assert.Equal(home.Id, player.CurrentServerId);
    }

    [Fact]
    public void AddMoney_ValidAmount_IncreasesMoney()
    {
        var player = DomainFactory.CreatePlayer(10);

        player.AddMoney(5);

        Assert.Equal(15m, player.Money);
    }

    [Fact]
    public void AddMoney_NegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        var player = DomainFactory.CreatePlayer(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => player.AddMoney(-1));
        Assert.Equal(10m, player.Money);
    }

    [Fact]
    public void TrySubtract_AffordableAmount_DeductsMoneyAndReturnsTrue()
    {
        var player = DomainFactory.CreatePlayer(10);

        var result = player.TrySubtractMoney(4);

        Assert.True(result);
        Assert.Equal(6m, player.Money);
    }

    [Fact]
    public void TrySubtract_InsufficientMoney_LeavesBalanceUnchangedAndReturnsFalse()
    {
        var player = DomainFactory.CreatePlayer(3);

        var result = player.TrySubtractMoney(4);

        Assert.False(result);
        Assert.Equal(3m, player.Money);
    }

    [Fact]
    public void TrySubtract_NegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        var player = DomainFactory.CreatePlayer(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => player.TrySubtractMoney(-1));
        Assert.Equal(10m, player.Money);
    }
}
