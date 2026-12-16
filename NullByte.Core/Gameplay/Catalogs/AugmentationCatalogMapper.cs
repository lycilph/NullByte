using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay.Catalogs;

public static class AugmentationCatalogMapper
{
    public static AugmentationCatalog Map(ProgressionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return new AugmentationCatalog(catalog.Augmentations.Select(augmentation =>
            new Augmentation(
                augmentation.Id,
                augmentation.Name,
                augmentation.Description,
                augmentation.FactionIds,
                augmentation.BasePrice,
                augmentation.BaseReputation,
                augmentation.Prerequisites,
                augmentation.Effects.ToDictionary(
                    item => Enum.TryParse<AugmentationEffectKind>(item.Key, true, out var modifier) && Enum.IsDefined(modifier)
                        ? modifier
                        : throw new InvalidOperationException($"Unknown augmentation modifier '{item.Key}'."),
                    item => item.Value),
                augmentation.Repeatable)));
    }
}