using NullByte.Core.Content;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay;

public sealed record ServerDefinition(
    ServerId Id,
    string Hostname,
    decimal StartingMoney,
    decimal MaximumMoney,
    double MinimumSecurity,
    double StartingSecurity,
    double BaseDifficulty,
    int RequiredHackingLevel,
    double GrowthParameter,
    double RamGb,
    ImmutableArray<ServerPort> SupportedPorts = default,
    int RequiredPorts = 0,
    bool StartingRootAccess = false);

public sealed record NetworkLink(ServerId From, ServerId To);

public sealed record InitialFile(ServerId ServerId, string Path, string Content);

/// <summary>Startup definition for a new run: network, seeded files, player start and random seed.</summary>
public sealed record GameSetup
{
    public required ImmutableArray<ServerDefinition> Servers { get; init; }

    public ImmutableArray<NetworkLink> Connections { get; init; } = [];

    public ImmutableArray<InitialFile> Files { get; init; } = [];

    public required ServerId HomeServerId { get; init; }

    public string StartingDirectory { get; init; } = string.Empty;

    public double StartingHackingExperience { get; init; }

    public ulong RandomSeed { get; init; }

    public required BalanceConfig Balance { get; init; }

    public required GameContent Content { get; init; }

    public ProgressionMode Mode { get; init; } = ProgressionMode.Tutorial;

    public ImmutableArray<string> InitialUnlocks { get; init; } = [];

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Balance);
        ArgumentNullException.ThrowIfNull(Content);
        if (!Enum.IsDefined(Mode))
            throw new ArgumentException($"Unknown progression mode '{Mode}'.", nameof(Mode));
        Balance.Validate();
        Content.Validate(Servers
            .Where(server => server is not null && !string.IsNullOrWhiteSpace(server.Hostname))
            .Select(server => server.Hostname)
            .ToArray());
        ValidateInitialUnlocks(InitialUnlocks);
        if (Servers.IsDefaultOrEmpty)
            throw new ArgumentException("A game setup requires at least one server.", nameof(Servers));
        if (!HomeServerId.IsValid)
            throw new ArgumentException("A home server ID is required.", nameof(HomeServerId));
        if (!double.IsFinite(StartingHackingExperience) || StartingHackingExperience < 0)
            throw new ArgumentOutOfRangeException(nameof(StartingHackingExperience), "Starting hacking experience must be finite and non-negative.");
        if (!VirtualPath.TryNormalizeDirectory(StartingDirectory, out _, out var directoryError))
            throw new ArgumentException(directoryError, nameof(StartingDirectory));

        var ids = new HashSet<ServerId>();
        var hostnames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var server in Servers)
        {
            ValidateServer(server);
            if (!ids.Add(server.Id))
                throw new ArgumentException($"Duplicate server ID '{server.Id}'.", nameof(Servers));
            if (!hostnames.Add(server.Hostname))
                throw new ArgumentException($"Duplicate server hostname '{server.Hostname}'.", nameof(Servers));
        }

        if (!ids.Contains(HomeServerId))
            throw new ArgumentException($"Home server ID '{HomeServerId}' is not defined in the server list.", nameof(HomeServerId));

        var links = new HashSet<(ServerId, ServerId)>();
        foreach (var link in Connections)
        {
            if (!ids.Contains(link.From) || !ids.Contains(link.To))
                throw new ArgumentException($"Connection '{link.From}' - '{link.To}' references an unknown server.", nameof(Connections));
            if (link.From == link.To)
                throw new ArgumentException($"Server '{link.From}' cannot connect to itself.", nameof(Connections));
            var pair = link.From.Value.CompareTo(link.To.Value) <= 0
                ? (link.From, link.To)
                : (link.To, link.From);
            if (!links.Add(pair))
                throw new ArgumentException($"Duplicate connection '{link.From}' - '{link.To}'.", nameof(Connections));
        }

        foreach (var file in Files)
        {
            if (!ids.Contains(file.ServerId))
                throw new ArgumentException($"Initial file '{file.Path}' references unknown server ID '{file.ServerId}'.", nameof(Files));
            if (!VirtualPath.TryNormalizeFile(file.Path, out _, out var error))
                throw new ArgumentException($"Initial file '{file.Path}' is invalid: {error}", nameof(Files));
            ArgumentNullException.ThrowIfNull(file.Content);
        }
    }

    private static void ValidateInitialUnlocks(ImmutableArray<string> unlocks)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unlockId in unlocks)
        {
            if (string.IsNullOrWhiteSpace(unlockId))
                throw new ArgumentException("Initial unlock IDs must be non-empty.", nameof(InitialUnlocks));
            if (!seen.Add(unlockId))
                throw new ArgumentException($"Duplicate initial unlock ID '{unlockId}'.", nameof(InitialUnlocks));
        }
    }

    private static void ValidateServer(ServerDefinition server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (!server.Id.IsValid)
            throw new ArgumentException("Server IDs must be non-empty and trimmed.", nameof(server));
        if (string.IsNullOrWhiteSpace(server.Hostname) || server.Hostname != server.Hostname.Trim())
            throw new ArgumentException("Server hostnames must be non-empty and trimmed.", nameof(server));
        if (server.StartingMoney < 0 || server.MaximumMoney < 0 || server.StartingMoney > server.MaximumMoney)
            throw new ArgumentOutOfRangeException(nameof(server), "Server money must be non-negative and no greater than its maximum.");
        if (!double.IsFinite(server.MinimumSecurity) || server.MinimumSecurity < 0 ||
            !double.IsFinite(server.StartingSecurity) || server.StartingSecurity < server.MinimumSecurity ||
            server.StartingSecurity > 100)
            throw new ArgumentOutOfRangeException(nameof(server), "Server security must be finite, at least the minimum security and at most 100.");
        if (!double.IsFinite(server.BaseDifficulty) || server.BaseDifficulty < 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Server base difficulty must be finite and non-negative.");
        if (server.RequiredHackingLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(server), "Required hacking level must be at least 1.");
        if (!double.IsFinite(server.GrowthParameter) || server.GrowthParameter < 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Growth parameter must be finite and non-negative.");
        if (!double.IsFinite(server.RamGb) || server.RamGb <= 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Server RAM must be finite and positive.");
        if (server.RequiredPorts < 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Required ports cannot be negative.");

        var supportedPorts = new HashSet<ServerPort>();
        if (!server.SupportedPorts.IsDefault)
        {
            foreach (var port in server.SupportedPorts)
            {
                if (!Enum.IsDefined(port))
                    throw new ArgumentException($"Server '{server.Hostname}' has an unknown port.", nameof(server));
                if (!supportedPorts.Add(port))
                    throw new ArgumentException($"Server '{server.Hostname}' contains duplicate port '{port}'.", nameof(server));
            }
        }
        if (server.RequiredPorts > supportedPorts.Count)
            throw new ArgumentOutOfRangeException(nameof(server), "Required ports cannot exceed supported ports.");
    }
}
