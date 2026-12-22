using NullByte.Core.Gameplay.Files;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

internal sealed class PlayerState
{
    private readonly HashSet<string> discoveredServers = new(StringComparer.OrdinalIgnoreCase);

    public PlayerState(string homeServer, string startingDirectory, double hackingExperience)
    {
        HomeServer = homeServer;
        CurrentServer = homeServer;
        CurrentDirectory = startingDirectory;
        HackingExperience = hackingExperience;
        discoveredServers.Add(homeServer);
    }

    public decimal Money { get; set; }

    public double HackingExperience { get; set; }

    public string HomeServer { get; private set; }

    public string CurrentServer { get; set; }

    public string CurrentDirectory { get; set; }

    public IReadOnlyCollection<string> DiscoveredServers => discoveredServers.ToArray();

    public bool HasDiscovered(string hostname) => discoveredServers.Contains(hostname);

    public bool Discover(string hostname) => discoveredServers.Add(hostname);

    public int GetHackingLevel(BalanceConfig balance, double skillMultiplier = 1d) =>
        HackingFormulas.CalculateLevel(HackingExperience, balance, skillMultiplier);

    internal static void ValidateSnapshot(SnapshotPlayer? player, SnapshotValidationContext context)
    {
        if (player is null)
            throw new ArgumentException("Save snapshot is missing player state.");

        if (player.Money < 0m)
            throw new ArgumentException("Saved player money cannot be negative.");
        if (!double.IsFinite(player.HackingExperience) || player.HackingExperience < 0d)
            throw new ArgumentException("Saved hacking experience must be finite and non-negative.");
        if (!context.TryGetServerDefinition(player.HomeServer, out _) ||
            !string.Equals(player.HomeServer, context.Setup.HomeHostname, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Saved home server '{player.HomeServer}' does not match the game setup.");
        }
        if (!context.TryGetServerDefinition(player.CurrentServer, out _))
            throw new ArgumentException($"Saved current server '{player.CurrentServer}' does not exist.");
        var currentDirectory = player.CurrentDirectory;
        if (currentDirectory is null ||
            !VirtualPath.TryNormalizeDirectory(currentDirectory, out var directory, out _) ||
            !string.Equals(directory, currentDirectory, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Saved current directory '{currentDirectory}' is invalid.");
        }
        if (player.DiscoveredServers.IsDefault)
            throw new ArgumentException("Save snapshot is missing discovered servers.");

        var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hostname in player.DiscoveredServers)
        {
            if (!context.TryGetServerDefinition(hostname, out _))
                throw new ArgumentException($"Save snapshot discovered unknown server '{hostname}'.");
            if (!discovered.Add(hostname))
                throw new ArgumentException($"Save snapshot contains duplicate discovered server '{hostname}'.");
        }
        if (!discovered.Contains(player.HomeServer))
            throw new ArgumentException("Saved discovered servers must include the home server.");
        if (!discovered.Contains(player.CurrentServer))
            throw new ArgumentException("Saved discovered servers must include the current server.");

        if (currentDirectory.Length > 0 &&
            !context.Directories.Any(entry =>
                string.Equals(entry.Hostname, player.CurrentServer, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(entry.Path, currentDirectory, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Saved current directory does not exist on the current server.");
        }
    }

    public SnapshotPlayer Capture() => new(
        Money,
        HackingExperience,
        HomeServer,
        CurrentServer,
        CurrentDirectory,
        discoveredServers
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray());

    public void Restore(SnapshotPlayer snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Money = snapshot.Money;
        HackingExperience = snapshot.HackingExperience;
        HomeServer = snapshot.HomeServer;
        CurrentServer = snapshot.CurrentServer;
        CurrentDirectory = snapshot.CurrentDirectory;
        discoveredServers.Clear();
        foreach (var hostname in snapshot.DiscoveredServers)
            discoveredServers.Add(hostname);
    }
}
