namespace NullByte.Content.Progression;

public sealed record FactionCatalogContentDefinition
{
    public IReadOnlyList<FactionDefinition> Factions { get; init; } = [];
}

public sealed record FactionDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public FactionRequirementsDefinition Requirements { get; init; } = new();
    public IReadOnlyList<string> Enemies { get; init; } = [];
    public IReadOnlyList<string> Work { get; init; } = [];
}

public sealed record FactionRequirementsDefinition
{
    public int HackingLevel { get; init; }
    public IReadOnlyList<string> BackdooredServers { get; init; } = [];
    public decimal Money { get; init; }
    public IReadOnlyDictionary<string, int> SkillLevels { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public int InstalledAugmentations { get; init; }
    public IReadOnlyDictionary<string, double> CompanyReputation { get; init; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
}

public sealed record AugmentationCatalogContentDefinition
{
    public IReadOnlyList<AugmentationDefinition> Augmentations { get; init; } = [];
}

public sealed record AugmentationDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> Factions { get; init; } = [];
    public decimal BasePrice { get; init; }
    public double BaseReputation { get; init; }
    public IReadOnlyList<string> Prerequisites { get; init; } = [];
    public IReadOnlyDictionary<string, double> Effects { get; init; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public bool Repeatable { get; init; }
}
