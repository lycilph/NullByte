namespace NullByte.Core.Gameplay.Network;

internal sealed class ServerState
{
    public ServerState(ServerDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        Hostname = definition.Hostname;
        Money = definition.StartingMoney;
        MaximumMoney = definition.MaximumMoney;
        MinimumSecurity = definition.MinimumSecurity;
        Security = definition.StartingSecurity;
        BaseDifficulty = definition.BaseDifficulty;
        RequiredHackingLevel = definition.RequiredHackingLevel;
        GrowthParameter = definition.GrowthParameter;
        RamGb = definition.RamGb;
    }

    public string Hostname { get; }

    public decimal Money { get; private set; }

    public decimal MaximumMoney { get; }

    public double MinimumSecurity { get; }

    public double Security { get; private set; }

    public double BaseDifficulty { get; }

    public int RequiredHackingLevel { get; }

    public double GrowthParameter { get; }

    public double RamGb { get; }

    public HashSet<string> Connections { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal void Restore(decimal money, double security)
    {
        Money = money;
        Security = security;
    }

    public decimal RemoveMoney(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        var removed = Math.Min(amount, Money);
        Money -= removed;
        return removed;
    }

    public double IncreaseSecurity(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        var increase = Math.Min(amount, 100 - Security);
        Security += increase;
        return increase;
    }
}
