using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Networking;

public sealed class Server
{
    public Server(
        ServerId id,
        string hostname,
        Money money,
        Money maximumMoney,
        double minimumSecurity,
        double security,
        double ramGb,
        bool hasRootAccess = false)
    {
        if (id.Value == Guid.Empty)
            throw new ArgumentException("A server ID cannot be empty.", nameof(id));

        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);

        if (money.Amount > maximumMoney.Amount)
            throw new ArgumentOutOfRangeException(nameof(money), "Server money cannot exceed its maximum.");

        if (!double.IsFinite(minimumSecurity) || minimumSecurity < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumSecurity));

        if (!double.IsFinite(security) || security < minimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(security), "Security cannot be below minimum security.");

        if (!double.IsFinite(ramGb) || ramGb <= 0)
            throw new ArgumentOutOfRangeException(nameof(ramGb));

        Id = id;
        Hostname = hostname.Trim();
        Money = money;
        MaximumMoney = maximumMoney;
        MinimumSecurity = minimumSecurity;
        Security = security;
        RamGb = ramGb;
        HasRootAccess = hasRootAccess;
    }

    public ServerId Id { get; }

    public string Hostname { get; private set; }

    public Money Money { get; private set; }

    public Money MaximumMoney { get; }

    public double MinimumSecurity { get; }

    public double Security { get; private set; }

    public double RamGb { get; }

    public bool HasRootAccess { get; private set; }

    public void SetMoney(Money money)
    {
        if (money.Amount > MaximumMoney.Amount)
            throw new ArgumentOutOfRangeException(nameof(money), "Server money cannot exceed its maximum.");

        Money = money;
    }

    public void SetSecurity(double security)
    {
        if (!double.IsFinite(security) || security < MinimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(security), "Security cannot be below minimum security.");

        Security = security;
    }

    public void GrantRootAccess() => HasRootAccess = true;

    internal void Rename(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        Hostname = hostname.Trim();
    }
}
