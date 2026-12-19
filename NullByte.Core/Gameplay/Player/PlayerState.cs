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

    public string HomeServer { get; }

    public string CurrentServer { get; set; }

    public string CurrentDirectory { get; set; }

    public IReadOnlyCollection<string> DiscoveredServers => discoveredServers.ToArray();

    public bool HasDiscovered(string hostname) => discoveredServers.Contains(hostname);

    public bool Discover(string hostname) => discoveredServers.Add(hostname);

    public int GetHackingLevel(BalanceConfig balance) =>
        HackingFormulas.CalculateLevel(HackingExperience, balance);
}
