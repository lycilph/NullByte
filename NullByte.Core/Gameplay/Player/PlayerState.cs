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
