namespace NullByte.Domain.Progression;

public sealed record FactionRequirements(
    int HackingLevel = 0,
    IReadOnlyList<string>? BackdooredServers = null,
    decimal Money = 0,
    IReadOnlyDictionary<Players.SkillKind, int>? SkillLevels = null,
    int InstalledAugmentations = 0,
    IReadOnlyDictionary<string, double>? CompanyReputation = null);
