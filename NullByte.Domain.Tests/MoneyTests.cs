using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Tests;

public sealed class MoneyTests
{
    [Fact]
    public void Constructor_NegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-1));
    }

    [Fact]
    public void Addition_TwoMoneyValues_AddsAmounts()
    {
        var result = new Money(10) + new Money(5);

        Assert.Equal(15m, result.Amount);
    }

    [Fact]
    public void Subtraction_ResultWouldBeNegative_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(5) - new Money(10));
    }
}
