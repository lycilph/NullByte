using NullByte.Content.Progression;
using NullByte.Core.Gameplay.Catalogs;
using System.Text.Json;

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

        return new ProgressionCatalog(
            factions.Factions.Select(faction => new NullByte.Core.Gameplay.Catalogs.FactionDefinition(
                faction.Name,
                faction.Name.Replace('-', ' '),
                faction.Description,
                new NullByte.Core.Gameplay.Catalogs.FactionRequirementsDefinition(
                    faction.Requirements.HackingLevel,
                    faction.Requirements.BackdooredServers,
                    faction.Requirements.Money,
                    faction.Requirements.SkillLevels,
                    faction.Requirements.InstalledAugmentations,
                    faction.Requirements.CompanyReputation),
                faction.Enemies,
                faction.Work)).ToArray(),
            augmentations.Augmentations.Select(augmentation => new NullByte.Core.Gameplay.Catalogs.AugmentationDefinition(
                augmentation.Name,
                augmentation.Name.Replace('-', ' '),
                augmentation.Description,
                augmentation.Factions,
                augmentation.BasePrice,
                augmentation.BaseReputation,
                augmentation.Prerequisites,
                augmentation.Effects,
                augmentation.Repeatable)).ToArray());
    }
}
