namespace NullByte.Core.Gameplay;

/// <summary>Validated immutable progression content loaded from the authored content pack.</summary>
public sealed record ProgressionCatalog(
    IReadOnlyList<FactionCatalogEntry> Factions,
    IReadOnlyList<AugmentationCatalogEntry> Augmentations);

public sealed record FactionCatalogEntry(
    string Id,
    string Name,
    string Description,
    FactionRequirementsEntry Requirements,
    IReadOnlyList<string> Enemies,
    IReadOnlyList<string> WorkKinds);

public sealed record FactionRequirementsEntry(
    int HackingLevel,
    IReadOnlyList<string> BackdooredServers,
    decimal Money,
    IReadOnlyDictionary<string, int> SkillLevels,
    int InstalledAugmentations,
    IReadOnlyDictionary<string, double> CompanyReputation);

public sealed record AugmentationCatalogEntry(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> FactionIds,
    decimal BasePrice,
    double BaseReputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<string, double> Effects,
    bool Repeatable);
