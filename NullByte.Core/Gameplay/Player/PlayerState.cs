using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

internal sealed class PlayerState : IPlayerStateView
{
    private readonly HashSet<string> discoveredServers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> skills = new(StringComparer.Ordinal);

    public PlayerState(string homeServer, string startingDirectory, double hackingExperience)
    {
        HomeServer = homeServer;
        CurrentServer = homeServer;
        CurrentDirectory = startingDirectory;
        foreach (var skillId in SkillIds.All)
            skills[skillId] = 0d;
        skills[SkillIds.Hacking] = hackingExperience;
        discoveredServers.Add(homeServer);
    }

    public decimal Money { get; set; }

    public double HackingExperience
    {
        get => GetExperience(SkillIds.Hacking);
        set => SetExperience(SkillIds.Hacking, value);
    }

    public string HomeServer { get; private set; }

    public string CurrentServer { get; set; }

    public string CurrentDirectory { get; set; }

    public IReadOnlyCollection<string> DiscoveredServers => discoveredServers.ToArray();

    public double GetExperience(string skillId)
    {
        ValidateKnownSkill(skillId);
        return skills[skillId];
    }

    public void AddExperience(string skillId, double amount)
    {
        ValidateKnownSkill(skillId);
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount), "Skill experience must be finite and non-negative.");
        skills[skillId] += amount;
    }

    public void SetExperience(string skillId, double amount)
    {
        ValidateKnownSkill(skillId);
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount), "Skill experience must be finite and non-negative.");
        skills[skillId] = amount;
    }

    public int GetLevel(string skillId, BalanceConfig balance, double skillMultiplier = 1d) =>
        SkillFormulas.CalculateLevel(GetExperience(skillId), balance, skillMultiplier);

    public int GetHackingLevel(BalanceConfig balance, double skillMultiplier = 1d) =>
        GetLevel(SkillIds.Hacking, balance, skillMultiplier);

    public bool HasDiscovered(string hostname) => discoveredServers.Contains(hostname);

    public bool Discover(string hostname) => discoveredServers.Add(hostname);

    internal static void ValidateSnapshot(SnapshotPlayer? player, SnapshotValidationContext context)
    {
        if (player is null)
            throw new ArgumentException("Save snapshot is missing player state.");

        if (player.Money < 0m)
            throw new ArgumentException("Saved player money cannot be negative.");
        if (player.Skills is null)
            throw new ArgumentException("Save snapshot is missing skill state.");
        foreach (var skillId in player.Skills.Keys)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"Save snapshot references unknown skill '{skillId}'.");
        }
        foreach (var skillId in SkillIds.All)
        {
            if (!player.Skills.TryGetValue(skillId, out var experience))
                throw new ArgumentException($"Save snapshot is missing skill '{skillId}'.");
            if (!double.IsFinite(experience) || experience < 0d)
                throw new ArgumentException($"Saved {SkillIds.GetDisplayName(skillId)} experience must be finite and non-negative.");
        }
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
        skills.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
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
        foreach (var skillId in SkillIds.All)
            skills[skillId] = snapshot.Skills.GetValueOrDefault(skillId);
        HomeServer = snapshot.HomeServer;
        CurrentServer = snapshot.CurrentServer;
        CurrentDirectory = snapshot.CurrentDirectory;
        discoveredServers.Clear();
        foreach (var hostname in snapshot.DiscoveredServers)
            discoveredServers.Add(hostname);
    }

    private static void ValidateKnownSkill(string skillId)
    {
        if (!SkillIds.IsKnown(skillId))
            throw new ArgumentOutOfRangeException(nameof(skillId), skillId, "Unknown skill.");
    }
}
