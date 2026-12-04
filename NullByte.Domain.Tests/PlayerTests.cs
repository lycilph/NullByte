using NullByte.Domain.Tests.Infrastructure;
using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Tests;

public sealed class PlayerTests
{
    [Fact]
    public void Credit_ValidAmount_IncreasesMoney()
    {
        var player = DomainFactory.CreatePlayer(10);

        player.Credit(new Money(5));

        Assert.Equal(new Money(15), player.Money);
    }

    [Fact]
    public void TrySpend_AffordableAmount_DeductsMoneyAndReturnsTrue()
    {
        var player = DomainFactory.CreatePlayer(10);

        var result = player.TrySpend(new Money(4));

        Assert.True(result);
        Assert.Equal(new Money(6), player.Money);
    }

    [Fact]
    public void TrySpend_InsufficientMoney_LeavesBalanceUnchangedAndReturnsFalse()
    {
        var player = DomainFactory.CreatePlayer(3);

        var result = player.TrySpend(new Money(4));

        Assert.False(result);
        Assert.Equal(new Money(3), player.Money);
    }
}
