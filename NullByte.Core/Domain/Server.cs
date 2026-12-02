using System.Diagnostics;

namespace NullByte.Core.Domain;

/// <summary>
/// Represents a server in the game network.
/// </summary>
[DebuggerDisplay("Hostname: {Hostname}, Security: {Security}, Max Ram: {MaximumRam}")]
public sealed class Server
{
    private double money;
    private double security;
    private double usedRam;
    private readonly List<string> openPorts;

    public Server(
        string hostname,
        double maximumMoney,
        double startingMoney,
        double baseDifficulty,
        double minimumSecurity,
        double startingSecurity,
        int requiredHackingLevel,
        double growthParameter,
        double maximumRam,
        bool hasRootAccess = false,
        bool hasBackdoor = false,
        ServerId? id = null,
        bool isCloudServer = false,
        IEnumerable<string>? ports = null,
        int requiredPorts = 0,
        IEnumerable<string>? openPorts = null)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ArgumentException("Host name cannot be empty.", nameof(hostname));
        if (!double.IsFinite(maximumMoney) || maximumMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumMoney), "Maximum money must be finite and non-negative.");
        if (!double.IsFinite(startingMoney) || startingMoney < 0 || startingMoney > maximumMoney)
            throw new ArgumentOutOfRangeException(nameof(startingMoney), "Starting money must be finite and between zero and maximum money.");
        if (!double.IsFinite(baseDifficulty) || baseDifficulty < minimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(baseDifficulty), "Base difficulty must be finite and at least minimum security.");
        if (!double.IsFinite(minimumSecurity) || minimumSecurity <= 0)
            throw new ArgumentOutOfRangeException(nameof(minimumSecurity), "Minimum security must be finite and non-negative.");
        if (!double.IsFinite(startingSecurity) || startingSecurity < minimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(startingSecurity), "Starting security must be finite and at least minimum security.");
        if (requiredHackingLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(requiredHackingLevel), "Required hacking level must be at least 1.");
        if (!double.IsFinite(growthParameter) || growthParameter < 0)
            throw new ArgumentOutOfRangeException(nameof(growthParameter), "Growth parameter must be finite and non-negative.");
        if (!double.IsFinite(maximumRam) || maximumRam < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumRam), "Maximum RAM must be finite and non-negative.");

        var exposedPorts = new List<string>();
        foreach (var port in ports ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(port))
                throw new ArgumentException("A port ID cannot be empty.", nameof(ports));
            if (exposedPorts.Contains(port, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"The port '{port}' is listed more than once.", nameof(ports));
            exposedPorts.Add(port);
        }

        if (requiredPorts < 0 || requiredPorts > exposedPorts.Count)
            throw new ArgumentOutOfRangeException(nameof(requiredPorts), "Required ports must be between zero and the number of ports the server exposes.");

        var alreadyOpen = new List<string>();
        foreach (var port in openPorts ?? Array.Empty<string>())
        {
            var exposed = exposedPorts.FirstOrDefault(p => string.Equals(p, port, StringComparison.OrdinalIgnoreCase));
            if (exposed is null)
                throw new ArgumentException($"The open port '{port}' is not one the server exposes.", nameof(openPorts));
            if (!alreadyOpen.Contains(exposed))
                alreadyOpen.Add(exposed);
        }

        Id = id ?? ServerId.New();
        if (Id.Value == Guid.Empty)
            throw new ArgumentException("Server ID cannot be empty.", nameof(id));

        Hostname = hostname;
        IsCloudServer = isCloudServer;

        MaximumMoney = maximumMoney;
        money = startingMoney;

        BaseDifficulty = baseDifficulty;

        MinimumSecurity = minimumSecurity;
        security = startingSecurity;

        RequiredHackingLevel = requiredHackingLevel;
        GrowthParameter = growthParameter;

        MaximumRam = maximumRam;

        HasRootAccess = hasRootAccess;
        HasBackdoor = hasBackdoor;

        Ports = exposedPorts;
        RequiredPorts = requiredPorts;
        this.openPorts = alreadyOpen;
    }

    /// <summary>
    /// Gets the immutable identity of this server.
    /// </summary>
    public ServerId Id { get; }

    public string Hostname { get; private set; }
    public bool IsCloudServer { get; }
    public double MaximumMoney { get; }
    public double Money => money;
    public double BaseDifficulty { get; }
    public double MinimumSecurity { get; }
    public double Security => security;
    public int RequiredHackingLevel { get; }
    public double GrowthParameter { get; }
    public bool HasRootAccess { get; private set; }

    /// <summary>
    /// Whether the player has installed a backdoor, which lets them connect directly to this server from anywhere.
    /// </summary>
    public bool HasBackdoor { get; private set; }

    /// <summary>The IDs of the ports this server exposes, in a fixed order. See <c>PortCatalog</c>.</summary>
    public IReadOnlyList<string> Ports { get; }

    /// <summary>How many of the exposed ports must be open before the server can be nuked.</summary>
    public int RequiredPorts { get; }

    /// <summary>The exposed ports that are open now, in the order of <see cref="Ports"/>.</summary>
    public IReadOnlyList<string> OpenPorts => Ports.Where(IsPortOpen).ToArray();

    public int OpenPortCount => openPorts.Count;

    /// <summary>Whether enough ports are open to nuke the server.</summary>
    public bool HasEnoughOpenPorts => openPorts.Count >= RequiredPorts;

    public bool HasPort(string portId)
        => Ports.Any(port => string.Equals(port, portId, StringComparison.OrdinalIgnoreCase));

    public bool IsPortOpen(string portId)
        => openPorts.Any(port => string.Equals(port, portId, StringComparison.OrdinalIgnoreCase));

    public double MaximumRam { get; private set; }
    public double UsedRam => usedRam;
    public double AvailableRam => MaximumRam - usedRam;

    internal void UpgradeRam(double newMaximumRam)
    {
        if (!double.IsFinite(newMaximumRam) || newMaximumRam <= MaximumRam)
            throw new ArgumentOutOfRangeException(nameof(newMaximumRam), "New maximum RAM must be finite and greater than the current maximum.");
        if (newMaximumRam < usedRam)
            throw new InvalidOperationException("The new maximum RAM cannot be lower than currently allocated RAM.");

        MaximumRam = newMaximumRam;
    }

    internal void Rename(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        Hostname = hostname;
    }

    public bool TryGainRootAccess(int hackingLevel)
    {
        if (HasRootAccess)
            return true;

        if (hackingLevel < RequiredHackingLevel)
            return false;

        GrantRootAccess();
        return true;
    }

    /// <summary>Opens one of the exposed ports. Returns false if the server has no such port or it is already open.</summary>
    internal bool OpenPort(string portId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(portId);

        var exposed = Ports.FirstOrDefault(port => string.Equals(port, portId, StringComparison.OrdinalIgnoreCase));
        if (exposed is null || openPorts.Contains(exposed))
            return false;

        openPorts.Add(exposed);
        return true;
    }

    internal void GrantRootAccess()
    {
        HasRootAccess = true;
    }

    internal void InstallBackdoor()
    {
        HasBackdoor = true;
    }

    internal double RemoveMoney(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        var removed = Math.Min(amount, money);

        money -= removed;

        return removed;
    }

    internal double AddMoney(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        var availableCapacity = MaximumMoney - money;
        var added = Math.Min(amount, availableCapacity);

        money += added;

        return added;
    }

    internal void IncreaseSecurity(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        security += amount;
    }

    internal double DecreaseSecurity(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        var removable = security - MinimumSecurity;
        var removed = Math.Min(amount, removable);

        security -= removed;

        return removed;
    }

    public void AllocateRam(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        if (amount > AvailableRam)
        {
            throw new InvalidOperationException(
                $"Server '{Hostname}' does not have enough available RAM.");
        }

        usedRam += amount;
    }

    public void ReleaseRam(double amount)
    {
        ValidateNonNegativeFinite(amount, nameof(amount));

        if (amount > usedRam)
        {
            throw new InvalidOperationException(
                $"Cannot release more RAM than is currently allocated on server '{Hostname}'.");
        }

        usedRam -= amount;
    }

    private static void ValidateNonNegativeFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(parameterName, "Value must be finite and non-negative.");
    }
}
