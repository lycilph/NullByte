using System.Diagnostics;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

[DebuggerDisplay("{Hostname} ({Id}), money = {Money}, security = {Security}, root = {HasRootAccess}")]
internal sealed class ServerState : IServerStateView
{
    private readonly HashSet<ServerPort> openPorts = [];

    public ServerState(ServerDefinition definition, bool isCloudServer = false)
    {
        ArgumentNullException.ThrowIfNull(definition);

        Id = definition.Id;
        Hostname = definition.Hostname;
        IsCloudServer = isCloudServer;
        Money = definition.StartingMoney;
        MaximumMoney = definition.MaximumMoney;
        MinimumSecurity = definition.MinimumSecurity;
        Security = definition.StartingSecurity;
        BaseDifficulty = definition.BaseDifficulty;
        RequiredHackingLevel = definition.RequiredHackingLevel;
        GrowthParameter = definition.GrowthParameter;
        RamGb = definition.RamGb;
        SupportedPorts = definition.SupportedPorts.IsDefault
            ? []
            : definition.SupportedPorts;
        RequiredPorts = definition.RequiredPorts;
        HasRootAccess = definition.StartingRootAccess;
    }

    public ServerId Id { get; }

    public string Hostname { get; private set; }

    public bool IsCloudServer { get; }

    public decimal Money { get; private set; }

    public decimal MaximumMoney { get; }

    public double MinimumSecurity { get; }

    public double Security { get; private set; }

    public double BaseDifficulty { get; }

    public int RequiredHackingLevel { get; }

    public double GrowthParameter { get; }

    public double RamGb { get; private set; }

    public ImmutableArray<ServerPort> SupportedPorts { get; }

    public int RequiredPorts { get; }

    public ImmutableArray<ServerPort> OpenPorts =>
        openPorts.OrderBy(port => port).ToImmutableArray();

    public bool HasRootAccess { get; private set; }

    public bool HasBackdoor { get; private set; }

    public HashSet<ServerId> Connections { get; } = [];

    public bool HasPortOpen(ServerPort port) => openPorts.Contains(port);

    internal void Rename(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        if (hostname != hostname.Trim())
            throw new ArgumentException("Server hostnames must be trimmed.", nameof(hostname));
        Hostname = hostname;
    }

    internal void UpgradeRam(double ramGb)
    {
        if (!double.IsFinite(ramGb) || ramGb <= 0d)
            throw new ArgumentOutOfRangeException(nameof(ramGb), "Server RAM must be finite and positive.");
        RamGb = ramGb;
    }

    public void OpenPort(ServerPort port)
    {
        if (!Enum.IsDefined(port))
            throw new ArgumentOutOfRangeException(nameof(port), port, "Unknown server port.");
        if (!SupportedPorts.Contains(port))
        {
            throw new InvalidOperationException(
                $"Port '{port}' is not supported by server '{Hostname}'.");
        }
        openPorts.Add(port);
    }

    public void GrantRootAccess() => HasRootAccess = true;

    public void InstallBackdoor()
    {
        if (!HasRootAccess)
            throw new InvalidOperationException("Root access is required to install a backdoor.");
        HasBackdoor = true;
    }

    internal void Restore(SnapshotServer snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Money = snapshot.Money;
        Security = snapshot.Security;
        openPorts.Clear();
        if (!snapshot.OpenPorts.IsDefault)
        {
            foreach (var port in snapshot.OpenPorts)
                openPorts.Add(port);
        }
        HasRootAccess = snapshot.HasRootAccess;
        HasBackdoor = snapshot.HasBackdoor;
    }

    public decimal AddMoney(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        var added = Math.Min(amount, MaximumMoney - Money);
        Money += added;
        return added;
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

    public double DecreaseSecurity(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        var decrease = Math.Min(amount, Security - MinimumSecurity);
        Security -= decrease;
        return decrease;
    }
}
