using System.Text.Json;
using NullByte.Content.Progression;
using NullByte.Core.Gameplay;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates authored faction and augmentation content.</summary>
public sealed class ProgressionCatalogProvider : IProgressionCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ContentManifestProvider manifestProvider;

    public ProgressionCatalogProvider() : this(new ContentManifestProvider()) { }
    public ProgressionCatalogProvider(string manifestPath) : this(new ContentManifestProvider(manifestPath)) { }
    public ProgressionCatalogProvider(ContentManifestProvider manifestProvider) =>
        this.manifestProvider = manifestProvider ?? throw new ArgumentNullException(nameof(manifestProvider));

    public ProgressionCatalog Load()
    {
        var factions = JsonSerializer.Deserialize<FactionCatalogContentDefinition>(File.ReadAllText(manifestProvider.GetContentFilePath("factions")), JsonOptions)
            ?? throw new InvalidDataException("The faction content is empty.");
        var augmentations = JsonSerializer.Deserialize<AugmentationCatalogContentDefinition>(File.ReadAllText(manifestProvider.GetContentFilePath("augmentations")), JsonOptions)
            ?? throw new InvalidDataException("The augmentation content is empty.");

        var errors = new ProgressionCatalogContentValidator().Validate(factions, augmentations);
        if (errors.Count > 0)
            throw new InvalidDataException($"The progression content is invalid:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");

        var factionDefinitions = factions.Factions.Select(faction => new FactionDefinition(
            faction.Name,
            faction.Name.Replace('-', ' '),
            faction.Description,
            new FactionRequirements(
                faction.Requirements.HackingLevel,
                faction.Requirements.BackdooredServers,
                faction.Requirements.Money,
                faction.Requirements.SkillLevels.ToDictionary(x => ParseSkill(x.Key), x => x.Value),
                faction.Requirements.InstalledAugmentations,
                faction.Requirements.CompanyReputation),
            faction.Enemies,
            faction.Work.Select(ParseWork).ToArray())).ToArray();

        var augmentationDefinitions = augmentations.Augmentations.Select(augmentation => new AugmentationDefinition(
            augmentation.Name,
            augmentation.Name.Replace('-', ' '),
            augmentation.Description,
            augmentation.Factions,
            augmentation.BasePrice,
            augmentation.BaseReputation,
            augmentation.Prerequisites,
            augmentation.Effects.ToDictionary(x => ParseModifier(x.Key), x => x.Value),
            augmentation.Repeatable)).ToArray();

        return new ProgressionCatalog(new FactionCatalog(factionDefinitions), new AugmentationCatalog(augmentationDefinitions));
    }

    private static SkillKind ParseSkill(string value) =>
        Enum.TryParse<SkillKind>(value, true, out var skill) && Enum.IsDefined(skill)
            ? skill
            : throw new InvalidDataException($"Unknown skill '{value}' in faction requirements.");

    private static FactionWorkKind ParseWork(string value) =>
        Enum.TryParse<FactionWorkKind>(value, true, out var kind) && Enum.IsDefined(kind)
            ? kind
            : throw new InvalidDataException($"Unknown faction work kind '{value}'.");

    private static AugmentationModifier ParseModifier(string value) =>
        Enum.TryParse<AugmentationModifier>(value, true, out var modifier) && Enum.IsDefined(modifier)
            ? modifier
            : throw new InvalidDataException($"Unknown augmentation modifier '{value}'.");
}
