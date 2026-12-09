using NullByte.Domain.Networking;
using NullByte.Domain.Tests.Infrastructure;

namespace NullByte.Domain.Tests;

public sealed class ServerTests
{
    [Fact]
    public void ServerId_ToString_UsesHyphenatedGuidFormat()
    {
        var value = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var serverId = new ServerId(value);

        Assert.Equal("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", serverId.ToString());
    }

    [Fact]
    public void Constructor_MoneyAboveMaximum_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Server(
                new ServerId(Guid.NewGuid()),
                "home",
                101,
                100,
                minimumSecurity: 1,
                security: 1,
                ramGb: 8));
    }

    [Fact]
    public void Constructor_SecurityBelowMinimum_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Server(
                new ServerId(Guid.NewGuid()),
                "home",
                0,
                100,
                minimumSecurity: 2,
                security: 1,
                ramGb: 8));
    }

    [Fact]
    public void SetMoney_AmountAboveMaximum_LeavesCurrentMoneyUnchanged()
    {
        var server = DomainFactory.CreateServer(money: 50);

        Assert.Throws<ArgumentOutOfRangeException>(() => server.SetMoney(101));

        Assert.Equal(50m, server.Money);
    }

    [Fact]
    public void SetMoney_NegativeAmount_LeavesCurrentMoneyUnchanged()
    {
        var server = DomainFactory.CreateServer(money: 50);

        Assert.Throws<ArgumentOutOfRangeException>(() => server.SetMoney(-1));

        Assert.Equal(50m, server.Money);
    }

    [Fact]
    public void GrantRootAccess_WhenCalled_SetsRootAccess()
    {
        var server = DomainFactory.CreateServer();

        server.GrantRootAccess();

        Assert.True(server.HasRootAccess);
    }
}
