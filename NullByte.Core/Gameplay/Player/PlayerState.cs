using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

internal sealed class PlayerState : IPlayerStateView
{
    private readonly HashSet<ServerId> discoveredServers = [];
    private readonly Dictionary<string, double> skills = new(StringComparer.Ordinal);

    public PlayerState(
        ServerId homeServerId,
        string startingDirectory,
        double hackingExperience,
        decimal startingMoney = 0m)
    {
        if (!homeServerId.IsValid)
            throw new ArgumentException("A home server ID is required.", nameof(homeServerId));
        if (startingMoney < 0m)
            throw new ArgumentOutOfRangeException(nameof(startingMoney), "Starting money cannot be negative.");
        HomeServerId = homeServerId;
        CurrentServerId = homeServerId;
        CurrentDirectory = startingDirectory;
        Money = startingMoney;
        foreach (var skillId in SkillIds.All)
            skills[skillId] = 0d;
        skills[SkillIds.Hacking] = hackingExperience;
        discoveredServers.Add(homeServerId);
    }

    public decimal Money { get; set; }

    public double HackingExperience
    {
        get => GetExperience(SkillIds.Hacking);
        set => SetExperience(SkillIds.Hacking, value);
    }

    public ServerId HomeServerId { get; private set; }

    public ServerId CurrentServerId { get; set; }

    public string CurrentDirectory { get; set; }

    public IReadOnlyCollection<ServerId> DiscoveredServers => discoveredServers.ToArray();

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

    public bool HasDiscovered(ServerId serverId) => discoveredServers.Contains(serverId);

    public bool Discover(ServerId serverId) => discoveredServers.Add(serverId);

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
        if (!player.HomeServerId.IsValid ||
            !context.TryGetServerDefinition(player.HomeServerId, out _) ||
            player.HomeServerId != context.Setup.HomeServerId)
        {
            throw new ArgumentException($"Saved home server '{player.HomeServerId}' does not match the game setup.");
        }
        if (!player.CurrentServerId.IsValid ||
            !context.TryGetServerDefinition(player.CurrentServerId, out _))
        {
            throw new ArgumentException($"Saved current server '{player.CurrentServerId}' does not exist.");
        }
        var currentDirectory = player.CurrentDirectory;
        if (currentDirectory is null ||
            !VirtualPath.TryNormalizeDirectory(currentDirectory, out var directory, out _) ||
            !string.Equals(directory, currentDirectory, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Saved current directory '{currentDirectory}' is invalid.");
        }
        if (player.DiscoveredServers.IsDefault)
            throw new ArgumentException("Save snapshot is missing discovered servers.");

        var discovered = new HashSet<ServerId>();
        foreach (var serverId in player.DiscoveredServers)
        {
            if (!serverId.IsValid || !context.TryGetServerDefinition(serverId, out _))
                throw new ArgumentException($"Save snapshot discovered unknown server '{serverId}'.");
            if (!discovered.Add(serverId))
                throw new ArgumentException($"Save snapshot contains duplicate discovered server '{serverId}'.");
        }
        if (!discovered.Contains(player.HomeServerId))
            throw new ArgumentException("Saved discovered servers must include the home server.");
        if (!discovered.Contains(player.CurrentServerId))
            throw new ArgumentException("Saved discovered servers must include the current server.");

        if (currentDirectory.Length > 0 &&
            !context.Directories.Any(entry =>
                entry.ServerId == player.CurrentServerId &&
                string.Equals(entry.Path, currentDirectory, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Saved current directory does not exist on the current server.");
        }
    }

    public SnapshotPlayer Capture() => new(
        Money,
        skills.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
        HomeServerId,
        CurrentServerId,
        CurrentDirectory,
        discoveredServers
            .OrderBy(serverId => serverId.Value)
            .ToImmutableArray());

    public void Restore(SnapshotPlayer snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Money = snapshot.Money;
        foreach (var skillId in SkillIds.All)
            skills[skillId] = snapshot.Skills.GetValueOrDefault(skillId);
        HomeServerId = snapshot.HomeServerId;
        CurrentServerId = snapshot.CurrentServerId;
        CurrentDirectory = snapshot.CurrentDirectory;
        discoveredServers.Clear();
        foreach (var serverId in snapshot.DiscoveredServers)
            discoveredServers.Add(serverId);
    }

    private static void ValidateKnownSkill(string skillId)
    {
        if (!SkillIds.IsKnown(skillId))
            throw new ArgumentOutOfRangeException(nameof(skillId), skillId, "Unknown skill.");
    }
}
