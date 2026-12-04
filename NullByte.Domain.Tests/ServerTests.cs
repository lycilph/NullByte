using NullByte.Domain.Networking;
using NullByte.Domain.Tests.Infrastructure;
using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Tests;

public sealed class ServerTests
{
    [Fact]
    public void Constructor_MoneyAboveMaximum_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Server(
                new ServerId(Guid.NewGuid()),
                "home",
                new Money(101),
                new Money(100),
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
                Money.Zero,
                new Money(100),
                minimumSecurity: 2,
                security: 1,
                ramGb: 8));
    }

    [Fact]
    public void SetMoney_AmountAboveMaximum_LeavesCurrentMoneyUnchanged()
    {
        var server = DomainFactory.CreateServer(money: 50);

        Assert.Throws<ArgumentOutOfRangeException>(() => server.SetMoney(new Money(101)));

        Assert.Equal(new Money(50), server.Money);
    }

    [Fact]
    public void SetSecurity_ValueBelowMinimum_LeavesCurrentSecurityUnchanged()
    {
        var server = DomainFactory.CreateServer();

        Assert.Throws<ArgumentOutOfRangeException>(() => server.SetSecurity(0));

        Assert.Equal(1, server.Security);
    }

    [Fact]
    public void GrantRootAccess_WhenCalled_SetsRootAccess()
    {
        var server = DomainFactory.CreateServer();

        server.GrantRootAccess();

        Assert.True(server.HasRootAccess);
    }
}
