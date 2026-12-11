using System.Collections.ObjectModel;

namespace NullByte.Domain.Progression;

public enum FactionWorkKind { Hacking, Field, Security }

public sealed record FactionRequirements(
    int HackingLevel = 0,
    IReadOnlyList<string>? BackdooredServers = null,
    decimal Money = 0,
    IReadOnlyDictionary<Players.SkillKind, int>? SkillLevels = null,
    int InstalledAugmentations = 0,
    IReadOnlyDictionary<string, double>? CompanyReputation = null);

public sealed record FactionDefinition(
    string Id,
    string Name,
    string Description,
    FactionRequirements Requirements,
    IReadOnlyList<string> Enemies,
    IReadOnlyList<FactionWorkKind> WorkKinds);

public sealed class FactionCatalog
{
    private readonly IReadOnlyDictionary<string, FactionDefinition> byId;

    public FactionCatalog(IEnumerable<FactionDefinition> factions)
    {
        ArgumentNullException.ThrowIfNull(factions);
        var items = factions.ToArray();
        if (items.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Description)))
            throw new ArgumentException("Faction identity and descriptive fields are required.", nameof(factions));
        var map = new Dictionary<string, FactionDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item.Requirements);
            if (!map.TryAdd(item.Id, item))
                throw new ArgumentException($"Faction '{item.Id}' is duplicated.", nameof(factions));
            if (item.Requirements.HackingLevel < 0 || item.Requirements.Money < 0 || item.Requirements.InstalledAugmentations < 0)
                throw new ArgumentException($"Faction '{item.Id}' has invalid requirements.", nameof(factions));
            if (item.WorkKinds.Count == 0 || item.WorkKinds.Distinct().Count() != item.WorkKinds.Count)
                throw new ArgumentException($"Faction '{item.Id}' must define unique work types.", nameof(factions));
        }

        foreach (var item in items)
        {
            if (item.Enemies.Any(enemy => !map.ContainsKey(enemy) || enemy.Equals(item.Id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Faction '{item.Id}' references an invalid enemy.", nameof(factions));
        }

        byId = new ReadOnlyDictionary<string, FactionDefinition>(map);
    }

    public IReadOnlyCollection<FactionDefinition> Factions => byId.Values.ToArray();
    public static FactionCatalog Empty { get; } = new([]);
    public bool TryGet(string id, out FactionDefinition? definition) => byId.TryGetValue(id, out definition);
    public FactionDefinition Get(string id) => byId.TryGetValue(id, out var value)
        ? value
        : throw new KeyNotFoundException($"Faction '{id}' was not found.");
}

public enum AugmentationModifier
{
    HackingSkill, HackingExperience, HackingChance, HackingSpeed, HackingMoney, HackingGrow,
    StrengthSkill, DefenseSkill, DexteritySkill, AgilitySkill, CharismaSkill,
    StrengthExperience, DefenseExperience, DexterityExperience, AgilityExperience, CharismaExperience,
    CrimeMoney, CrimeSuccess, JobSalary, JobReputation, FactionReputation, BotnetProduction, BotnetCost
}

public sealed record AugmentationDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> FactionIds,
    decimal BasePrice,
    double BaseReputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<AugmentationModifier, double> Effects,
    bool Repeatable = false);

public sealed class AugmentationCatalog
{
    private readonly IReadOnlyDictionary<string, AugmentationDefinition> byId;

    public AugmentationCatalog(IEnumerable<AugmentationDefinition> augmentations)
    {
        ArgumentNullException.ThrowIfNull(augmentations);
        var items = augmentations.ToArray();
        var map = new Dictionary<string, AugmentationDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Description))
                throw new ArgumentException("Augmentation identity and descriptive fields are required.", nameof(augmentations));
            if (item.BasePrice < 0 || !double.IsFinite(item.BaseReputation) || item.BaseReputation < 0)
                throw new ArgumentException($"Augmentation '{item.Id}' has invalid purchase requirements.", nameof(augmentations));
            if (item.Effects.Count == 0 || item.Effects.Any(effect => !double.IsFinite(effect.Value) || effect.Value <= 0))
                throw new ArgumentException($"Augmentation '{item.Id}' has invalid effects.", nameof(augmentations));
            if (!map.TryAdd(item.Id, item))
                throw new ArgumentException($"Augmentation '{item.Id}' is duplicated.", nameof(augmentations));
        }

        foreach (var item in items)
        {
            if (item.Prerequisites.Any(id => !map.ContainsKey(id) || id.Equals(item.Id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Augmentation '{item.Id}' references an invalid prerequisite.", nameof(augmentations));
        }

        byId = new ReadOnlyDictionary<string, AugmentationDefinition>(map);
    }

    public IReadOnlyCollection<AugmentationDefinition> Augmentations => byId.Values.ToArray();
    public bool TryGet(string id, out AugmentationDefinition? definition) => byId.TryGetValue(id, out definition);
    public AugmentationDefinition Get(string id) => byId.TryGetValue(id, out var value)
        ? value
        : throw new KeyNotFoundException($"Augmentation '{id}' was not found.");
}
