using System.Text.Json;
using System.Text.RegularExpressions;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;

namespace NullByte.Core.World;

/// <summary>
/// Loads and validates the factions and the augmentations from their serialized world definitions.
/// </summary>
/// <remarks>
/// Every problem is reported as an <see cref="InvalidDataException"/> that says which entry is wrong,
/// so a typo in a data file is easy to find.
/// </remarks>
public sealed partial class ProgressionCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Names are typed as command arguments, so they are lowercase slugs, like hostnames.
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex NamePattern();

    /// <summary>Loads the factions from JSON.</summary>
    public FactionCatalog LoadFactions(string json)
        => LoadFactions(Deserialize<FactionCatalogDefinition>(json, "Faction catalog"));

    /// <summary>Loads the augmentations from JSON. They are checked against the factions that sell them.</summary>
    public AugmentationCatalog LoadAugmentations(string json, FactionCatalog factions)
        => LoadAugmentations(Deserialize<AugmentationCatalogDefinition>(json, "Augmentation catalog"), factions);

    /// <summary>Builds the factions from an already deserialized definition.</summary>
    public FactionCatalog LoadFactions(FactionCatalogDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var factions = definition.Factions.Select(CreateFaction).ToList();
        RequireUniqueNames(factions.Select(f => f.Name), "faction");

        var names = factions.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var faction in factions)
        {
            foreach (var enemy in faction.Enemies)
            {
                if (!names.Contains(enemy))
                    throw Invalid($"Faction '{faction.Name}' has an unknown enemy '{enemy}'.");

                if (enemy == faction.Name)
                    throw Invalid($"Faction '{faction.Name}' cannot be its own enemy.");
            }
        }

        return new FactionCatalog(factions);
    }

    /// <summary>Builds the augmentations from an already deserialized definition.</summary>
    public AugmentationCatalog LoadAugmentations(AugmentationCatalogDefinition definition, FactionCatalog factions)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(factions);

        var augmentations = definition.Augmentations.Select(entry => CreateAugmentation(entry, factions)).ToList();
        RequireUniqueNames(augmentations.Select(a => a.Name), "augmentation");

        var names = augmentations.Select(a => a.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var augmentation in augmentations)
        {
            foreach (var prerequisite in augmentation.Prerequisites)
            {
                if (!names.Contains(prerequisite))
                    throw Invalid($"Augmentation '{augmentation.Name}' has an unknown prerequisite '{prerequisite}'.");

                if (prerequisite == augmentation.Name)
                    throw Invalid($"Augmentation '{augmentation.Name}' cannot need itself.");
            }
        }

        RequireNoPrerequisiteCycles(augmentations);

        return new AugmentationCatalog(augmentations);
    }

    private static FactionDefinition CreateFaction(FactionEntryDefinition entry)
    {
        var name = RequireName(entry.Name, "faction");
        var context = $"faction '{name}'";

        if (string.IsNullOrWhiteSpace(entry.Description))
            throw Invalid($"The {context} has no description.");

        var requirements = CreateRequirements(entry.Requirements, context);

        var enemies = (entry.Enemies ?? []).Select(enemy => RequireName(enemy, $"enemy of {context}")).ToList();
        RequireUniqueNames(enemies, $"enemy of {context}");

        if (entry.Work.Count == 0)
            throw Invalid($"The {context} must offer at least one kind of work.");

        var work = new List<FactionWorkKind>();

        foreach (var text in entry.Work)
        {
            if (!Enum.TryParse<FactionWorkKind>(text, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
                throw Invalid($"The {context} has unknown work '{text}'. The kinds are {string.Join(", ", Enum.GetNames<FactionWorkKind>().Select(n => n.ToLowerInvariant()))}.");

            if (work.Contains(kind))
                throw Invalid($"The {context} lists {text} work twice.");

            work.Add(kind);
        }

        return new FactionDefinition(name, entry.Description, requirements, enemies, work);
    }

    private static FactionRequirements CreateRequirements(FactionRequirementsDefinition? definition, string context)
    {
        if (definition is null)
            return FactionRequirements.None;

        if (definition.HackingLevel < 0)
            throw Invalid($"The {context} requirement hackingLevel cannot be negative.");

        if (!double.IsFinite(definition.Money) || definition.Money < 0)
            throw Invalid($"The {context} requirement money must be finite and not negative.");

        if (definition.InstalledAugmentations < 0)
            throw Invalid($"The {context} requirement installedAugmentations cannot be negative.");

        var skills = new Dictionary<SkillKind, int>();

        foreach (var (skillName, level) in definition.SkillLevels ?? new Dictionary<string, int>())
        {
            if (!Enum.TryParse<SkillKind>(skillName, ignoreCase: true, out var skill) || !Enum.IsDefined(skill))
                throw Invalid($"The {context} requirement skillLevels has an unknown skill '{skillName}'.");

            if (level < 1)
                throw Invalid($"The {context} requirement skillLevels '{skillName}' must be at least 1.");

            skills[skill] = level;
        }

        var servers = (definition.BackdooredServers ?? []).ToList();
        if (servers.Any(string.IsNullOrWhiteSpace))
            throw Invalid($"The {context} requirement backdooredServers has an empty hostname.");

        var companies = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var (company, reputation) in definition.CompanyReputation ?? new Dictionary<string, double>())
        {
            if (!double.IsFinite(reputation) || reputation <= 0)
                throw Invalid($"The {context} requirement companyReputation '{company}' must be more than zero.");

            companies[RequireName(company, $"company in the {context} requirements")] = reputation;
        }

        return new FactionRequirements(definition.HackingLevel, servers, definition.Money, skills, definition.InstalledAugmentations, companies);
    }

    private static AugmentationDefinition CreateAugmentation(AugmentationEntryDefinition entry, FactionCatalog factions)
    {
        var name = RequireName(entry.Name, "augmentation");
        var context = $"augmentation '{name}'";

        if (string.IsNullOrWhiteSpace(entry.Description))
            throw Invalid($"The {context} has no description.");

        if (!double.IsFinite(entry.BasePrice) || entry.BasePrice <= 0)
            throw Invalid($"The {context} basePrice must be more than zero.");

        if (!double.IsFinite(entry.BaseReputation) || entry.BaseReputation < 0)
            throw Invalid($"The {context} baseReputation must be finite and not negative.");

        var sellers = (entry.Factions ?? []).ToList();

        // A repeatable augmentation is sold by every faction; any other must be sold by at least one.
        if (entry.Repeatable && sellers.Count > 0)
            throw Invalid($"The repeatable {context} is sold by every faction, so it must not list any.");

        if (!entry.Repeatable && sellers.Count == 0)
            throw Invalid($"The {context} must be sold by at least one faction.");

        foreach (var seller in sellers)
        {
            if (!factions.TryGet(seller, out _))
                throw Invalid($"The {context} is sold by an unknown faction '{seller}'.");
        }

        RequireUniqueNames(sellers, $"faction selling {context}");

        if (entry.Effects.Count == 0)
            throw Invalid($"The {context} must change at least one thing.");

        var effects = new Dictionary<ModifierKind, double>();

        foreach (var (modifierName, value) in entry.Effects)
        {
            if (!Enum.TryParse<ModifierKind>(modifierName, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
                throw Invalid($"The {context} has an unknown effect '{modifierName}'.");

            if (!double.IsFinite(value) || value <= 0)
                throw Invalid($"The {context} effect '{modifierName}' must be more than zero.");

            if (effects.ContainsKey(kind))
                throw Invalid($"The {context} has the effect '{modifierName}' twice.");

            effects[kind] = value;
        }

        var prerequisites = (entry.Prerequisites ?? []).ToList();

        if (entry.Repeatable && prerequisites.Count > 0)
            throw Invalid($"The repeatable {context} cannot have prerequisites.");

        return new AugmentationDefinition(name, entry.Description, sellers, entry.BasePrice, entry.BaseReputation, prerequisites, effects, entry.Repeatable);
    }

    private static void RequireNoPrerequisiteCycles(IReadOnlyList<AugmentationDefinition> augmentations)
    {
        var byName = augmentations.ToDictionary(a => a.Name, StringComparer.Ordinal);

        foreach (var start in augmentations)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>(start.Prerequisites);

            while (pending.Count > 0)
            {
                var name = pending.Pop();

                if (name == start.Name)
                    throw Invalid($"Augmentation '{start.Name}' needs itself, through other augmentations.");

                if (seen.Add(name))
                {
                    foreach (var next in byName[name].Prerequisites)
                        pending.Push(next);
                }
            }
        }
    }

    private static T Deserialize<T>(string json, string what) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException($"{what} JSON cannot be empty.", nameof(json));

        T? definition;
        try
        {
            definition = JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{what} JSON is invalid: {ex.Message}", ex);
        }

        return definition ?? throw new InvalidDataException($"{what} JSON did not contain a valid definition.");
    }

    private static string RequireName(string? name, string what)
    {
        if (string.IsNullOrWhiteSpace(name) || !NamePattern().IsMatch(name))
            throw Invalid($"A {what} has the name '{name}'. Names are lowercase letters and digits, separated by single hyphens.");

        return name;
    }

    private static void RequireUniqueNames(IEnumerable<string> names, string what)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (!seen.Add(name))
                throw Invalid($"The {what} '{name}' is defined twice.");
        }
    }

    private static InvalidDataException Invalid(string message) => new(message);
}
