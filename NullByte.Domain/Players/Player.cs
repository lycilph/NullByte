namespace NullByte.Domain.Players;

public sealed class Player
{
    public Player(decimal money)
    {
        if (money < 0)
            throw new ArgumentOutOfRangeException(nameof(money), "Money cannot be negative.");

        Money = money;
    }

    public decimal Money { get; private set; }

    public void AddMoney(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount cannot be negative.");

        Money += amount;
    }

    public bool TrySubtractMoney(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount cannot be negative.");

        if (Money < amount)
            return false;

        Money -= amount;
        return true;
    }
}
