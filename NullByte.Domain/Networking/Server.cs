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
        bool hasRootAccess = false)
    {
        if (id.Value == Guid.Empty)
            throw new ArgumentException("A server ID cannot be empty.", nameof(id));

        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);

        if (money < 0)
            throw new ArgumentOutOfRangeException(nameof(money), "Server money cannot be negative.");

        if (maximumMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumMoney), "Maximum money cannot be negative.");

        if (money > maximumMoney)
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

    public decimal Money { get; private set; }

    public decimal MaximumMoney { get; }

    public double MinimumSecurity { get; }

    public double Security { get; private set; }

    public double RamGb { get; }

    public bool HasRootAccess { get; private set; }

    public void SetMoney(decimal money)
    {
        if (money < 0 || money > MaximumMoney)
            throw new ArgumentOutOfRangeException(nameof(money), "Server money must be between zero and its maximum.");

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
