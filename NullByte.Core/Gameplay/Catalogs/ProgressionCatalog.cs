namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Validated immutable progression content loaded from the authored content pack.</summary>
public sealed record ProgressionCatalog(
    IReadOnlyList<FactionDefinition> Factions,
    IReadOnlyList<AugmentationDefinition> Augmentations);

public sealed record FactionDefinition(
    string Id,
    string Name,
    string Description,
    FactionRequirementsDefinition Requirements,
    IReadOnlyList<string> Enemies,
    IReadOnlyList<string> WorkKinds);

public sealed record FactionRequirementsDefinition(
    int HackingLevel,
    IReadOnlyList<string> BackdooredServers,
    decimal Money,
    IReadOnlyDictionary<string, int> SkillLevels,
    int InstalledAugmentations,
    IReadOnlyDictionary<string, double> CompanyReputation);

public sealed record AugmentationDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> FactionIds,
    decimal BasePrice,
    double BaseReputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<string, double> Effects,
    bool Repeatable);
