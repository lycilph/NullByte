using NullByte.Core.Domain.Progression;

namespace NullByte.Core.World;

/// <summary>Loads the factions and augmentations that ship with the game.</summary>
public static class ProgressionCatalogFactory
{
    private static readonly string FactionsPath = Path.Combine("Data", "factions.json");
    private static readonly string AugmentationsPath = Path.Combine("Data", "augmentations.json");

    /// <summary>Loads the shipped factions.</summary>
    public static FactionCatalog CreateDefaultFactions()
        => new ProgressionCatalogLoader().LoadFactions(Read(FactionsPath, "faction"));

    /// <summary>Loads the shipped augmentations, checked against the given factions.</summary>
    public static AugmentationCatalog CreateDefaultAugmentations(FactionCatalog factions)
        => new ProgressionCatalogLoader().LoadAugmentations(Read(AugmentationsPath, "augmentation"), factions);

    private static string Read(string relativePath, string what)
    {
        var path = Path.Combine(AppContext.BaseDirectory, relativePath);

        if (!File.Exists(path))
            throw new FileNotFoundException($"The {what} catalog could not be found.", path);

        return File.ReadAllText(path);
    }
}
