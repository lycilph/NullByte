using System.Diagnostics;

namespace NullByte.Domain.Networking;

[DebuggerDisplay("{Hostname,nq} | $={Money,nq}/{MaximumMoney,nq} | Sec={Security,nq} | Root={HasRootAccess}")]
public sealed class Server
{
    public Server(
        ServerId id,
        string hostname,
        decimal money,
        decimal maximumMoney,
        double minimumSecurity,
        double security,
        double ramGb,
        bool hasRootAccess = false,
        double baseDifficulty = 0,
        int requiredHackingLevel = 1,
        double growthParameter = 0,
        bool hasBackdoor = false)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("A server ID cannot be empty.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        if (money < 0) throw new ArgumentOutOfRangeException(nameof(money));
        if (maximumMoney < 0) throw new ArgumentOutOfRangeException(nameof(maximumMoney));
        if (money > maximumMoney) throw new ArgumentOutOfRangeException(nameof(money));
        if (!double.IsFinite(minimumSecurity) || minimumSecurity < 0) throw new ArgumentOutOfRangeException(nameof(minimumSecurity));
        if (!double.IsFinite(security) || security < minimumSecurity) throw new ArgumentOutOfRangeException(nameof(security));
        if (!double.IsFinite(ramGb) || ramGb <= 0) throw new ArgumentOutOfRangeException(nameof(ramGb));
        if (!double.IsFinite(baseDifficulty) || baseDifficulty < 0) throw new ArgumentOutOfRangeException(nameof(baseDifficulty));
        if (requiredHackingLevel < 1) throw new ArgumentOutOfRangeException(nameof(requiredHackingLevel));
        if (!double.IsFinite(growthParameter) || growthParameter < 0) throw new ArgumentOutOfRangeException(nameof(growthParameter));

        Id = id;
        Hostname = hostname.Trim();
        Money = money;
        MaximumMoney = maximumMoney;
        MinimumSecurity = minimumSecurity;
        Security = security;
        RamGb = ramGb;
        HasRootAccess = hasRootAccess;
        BaseDifficulty = baseDifficulty;
        RequiredHackingLevel = requiredHackingLevel;
        GrowthParameter = growthParameter;
        HasBackdoor = hasBackdoor;
    }

    public ServerId Id { get; }
    public string Hostname { get; private set; }
    public decimal Money { get; private set; }
    public decimal MaximumMoney { get; }
    public double MinimumSecurity { get; }
    public double Security { get; private set; }
    public double RamGb { get; }
    public bool HasRootAccess { get; private set; }
    public double BaseDifficulty { get; }
    public int RequiredHackingLevel { get; }
    public double GrowthParameter { get; }
    public bool HasBackdoor { get; private set; }

    public void SetMoney(decimal money)
    {
        if (money < 0 || money > MaximumMoney) throw new ArgumentOutOfRangeException(nameof(money));
        Money = money;
    }

    public void SetSecurity(double security)
    {
        if (!double.IsFinite(security) || security < MinimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(security));
        Security = security;
    }

    public decimal RemoveMoney(decimal amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var removed = Math.Min(amount, Money);
        Money -= removed;
        return removed;
    }

    public decimal AddMoney(decimal amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var added = Math.Min(amount, MaximumMoney - Money);
        Money += added;
        return added;
    }

    public void IncreaseSecurity(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        SetSecurity(Security + amount);
    }

    public double DecreaseSecurity(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var removed = Math.Min(amount, Security - MinimumSecurity);
        Security -= removed;
        return removed;
    }

    public void GrantRootAccess() => HasRootAccess = true;
    public void InstallBackdoor() => HasBackdoor = true;

    internal void Rename(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        Hostname = hostname.Trim();
    }
}
