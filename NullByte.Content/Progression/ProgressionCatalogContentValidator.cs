namespace NullByte.Content.Progression;

public sealed class ProgressionCatalogContentValidator
{
    private static readonly HashSet<string> WorkKinds = new(StringComparer.OrdinalIgnoreCase) { "hacking", "field", "security" };
    private static readonly HashSet<string> Skills = new(StringComparer.OrdinalIgnoreCase) { "hacking", "strength", "defense", "dexterity", "agility", "charisma" };
    private static readonly HashSet<string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "hackingSkill", "hackingExperience", "hackingChance", "hackingSpeed", "hackingMoney", "hackingGrow",
        "strengthSkill", "defenseSkill", "dexteritySkill", "agilitySkill", "charismaSkill",
        "strengthExperience", "defenseExperience", "dexterityExperience", "agilityExperience", "charismaExperience",
        "crimeMoney", "crimeSuccess", "jobSalary", "jobReputation", "factionReputation", "botnetProduction", "botnetCost"
    };

    public IReadOnlyList<string> Validate(FactionCatalogContentDefinition factions, AugmentationCatalogContentDefinition augmentations)
    {
        ArgumentNullException.ThrowIfNull(factions);
        ArgumentNullException.ThrowIfNull(augmentations);
        List<string> errors = [];
        var factionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in factions.Factions)
        {
            if (string.IsNullOrWhiteSpace(faction.Name) || !factionIds.Add(faction.Name))
                errors.Add($"Faction name '{faction.Name}' is empty or duplicated.");
            if (string.IsNullOrWhiteSpace(faction.Description)) errors.Add($"Faction '{faction.Name}' needs a description.");
            if (faction.Work.Count == 0 || faction.Work.Any(x => !WorkKinds.Contains(x)) || faction.Work.Distinct(StringComparer.OrdinalIgnoreCase).Count() != faction.Work.Count)
                errors.Add($"Faction '{faction.Name}' has invalid work kinds.");
            var req = faction.Requirements;
            if (req.HackingLevel < 0 || req.Money < 0 || req.InstalledAugmentations < 0) errors.Add($"Faction '{faction.Name}' has negative requirements.");
            if (req.SkillLevels.Any(x => !Skills.Contains(x.Key) || x.Value < 0)) errors.Add($"Faction '{faction.Name}' has invalid skill requirements.");
            if (req.CompanyReputation.Any(x => string.IsNullOrWhiteSpace(x.Key) || !double.IsFinite(x.Value) || x.Value < 0)) errors.Add($"Faction '{faction.Name}' has invalid company reputation requirements.");
        }

        foreach (var faction in factions.Factions)
            if (faction.Enemies.Any(enemy => !factionIds.Contains(enemy) || enemy.Equals(faction.Name, StringComparison.OrdinalIgnoreCase)))
                errors.Add($"Faction '{faction.Name}' references an unknown or itself as an enemy.");

        var augmentationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var augmentation in augmentations.Augmentations)
        {
            if (string.IsNullOrWhiteSpace(augmentation.Name) || !augmentationIds.Add(augmentation.Name))
                errors.Add($"Augmentation name '{augmentation.Name}' is empty or duplicated.");
            if (string.IsNullOrWhiteSpace(augmentation.Description)) errors.Add($"Augmentation '{augmentation.Name}' needs a description.");
            if (augmentation.BasePrice < 0 || !double.IsFinite(augmentation.BaseReputation) || augmentation.BaseReputation < 0)
                errors.Add($"Augmentation '{augmentation.Name}' has invalid price or reputation.");
            if (augmentation.Effects.Count == 0 || augmentation.Effects.Any(x => !Modifiers.Contains(x.Key) || !double.IsFinite(x.Value) || x.Value <= 0))
                errors.Add($"Augmentation '{augmentation.Name}' has invalid or empty effects.");
            if (augmentation.Factions.Any(x => !factionIds.Contains(x)))
                errors.Add($"Augmentation '{augmentation.Name}' references an unknown seller faction.");
            if (augmentation.Prerequisites.Any(x => x.Equals(augmentation.Name, StringComparison.OrdinalIgnoreCase)))
                errors.Add($"Augmentation '{augmentation.Name}' cannot require itself.");
        }

        foreach (var augmentation in augmentations.Augmentations)
            if (augmentation.Prerequisites.Any(x => !augmentationIds.Contains(x)))
                errors.Add($"Augmentation '{augmentation.Name}' references an unknown prerequisite.");

        if (factions.Factions.Count == 0) errors.Add("Faction catalogue must not be empty.");
        if (augmentations.Augmentations.Count == 0) errors.Add("Augmentation catalogue must not be empty.");
        return errors;
    }
}
