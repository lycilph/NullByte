namespace NullByte.Core.Domain.Progression;

/// <summary>The kinds of work a member can do for a faction to earn its reputation.</summary>
public enum FactionWorkKind
{
    Hacking,
    Field,
    Security
}

/// <summary>
/// What it takes to be invited by a faction. Every condition that is set must hold at the same time.
/// </summary>
/// <param name="HackingLevel">The hacking level needed (0 for none).</param>
/// <param name="BackdooredServers">Servers that must carry the player's backdoor.</param>
/// <param name="Money">The money the player must have (0 for none).</param>
/// <param name="SkillLevels">The level needed in each of these skills.</param>
/// <param name="InstalledAugmentations">How many augmentations must be installed (0 for none).</param>
/// <param name="CompanyReputation">The reputation needed with each of these companies.</param>
public sealed record FactionRequirements(
    int HackingLevel,
    IReadOnlyList<string> BackdooredServers,
    double Money,
    IReadOnlyDictionary<SkillKind, int> SkillLevels,
    int InstalledAugmentations,
    IReadOnlyDictionary<string, double> CompanyReputation)
{
    /// <summary>A faction that asks for nothing.</summary>
    public static FactionRequirements None { get; } = new(
        0, [], 0, new Dictionary<SkillKind, int>(), 0, new Dictionary<string, double>());
}

/// <summary>
/// One faction as the game data describes it.
/// </summary>
/// <param name="Name">The name the player types: a lowercase slug.</param>
/// <param name="Description">What it is, in a sentence.</param>
/// <param name="Requirements">What it takes to be invited.</param>
/// <param name="Enemies">Factions that cannot be joined together with this one.</param>
/// <param name="WorkKinds">The work a member can do for it.</param>
public sealed record FactionDefinition(
    string Name,
    string Description,
    FactionRequirements Requirements,
    IReadOnlyList<string> Enemies,
    IReadOnlyList<FactionWorkKind> WorkKinds);
