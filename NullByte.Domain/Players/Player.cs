using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Players;

public sealed class Player
{
    public Player(Money money)
    {
        Money = money;
    }

    public Money Money { get; private set; }

    public void Credit(Money amount)
    {
        Money += amount;
    }

    public bool TrySpend(Money amount)
    {
        if (!Money.CanAfford(amount))
            return false;

        Money -= amount;
        return true;
    }
}
