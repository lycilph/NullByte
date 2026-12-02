namespace NullByte.Core.World;

/// <summary>
/// Describes the factions as loaded from world data. Skills, work kinds and modifiers are
/// written by name and checked by <see cref="ProgressionCatalogLoader"/>.
/// </summary>
public sealed record FactionCatalogDefinition
{
    public required IReadOnlyList<FactionEntryDefinition> Factions { get; init; }
}

public sealed record FactionEntryDefinition
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public FactionRequirementsDefinition? Requirements { get; init; }
    public IReadOnlyList<string>? Enemies { get; init; }
    public required IReadOnlyList<string> Work { get; init; }
}

public sealed record FactionRequirementsDefinition
{
    public int HackingLevel { get; init; }
    public IReadOnlyList<string>? BackdooredServers { get; init; }
    public double Money { get; init; }
    public IReadOnlyDictionary<string, int>? SkillLevels { get; init; }
    public int InstalledAugmentations { get; init; }
    public IReadOnlyDictionary<string, double>? CompanyReputation { get; init; }
}

/// <summary>Describes the augmentations as loaded from world data.</summary>
public sealed record AugmentationCatalogDefinition
{
    public required IReadOnlyList<AugmentationEntryDefinition> Augmentations { get; init; }
}

public sealed record AugmentationEntryDefinition
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public IReadOnlyList<string>? Factions { get; init; }
    public required double BasePrice { get; init; }
    public required double BaseReputation { get; init; }
    public IReadOnlyList<string>? Prerequisites { get; init; }
    public required IReadOnlyDictionary<string, double> Effects { get; init; }
    public bool Repeatable { get; init; }
}
