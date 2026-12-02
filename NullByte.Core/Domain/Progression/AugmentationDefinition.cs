namespace NullByte.Core.Domain.Progression;

/// <summary>
/// One augmentation as the game data describes it.
/// </summary>
/// <param name="Name">The name the player types: a lowercase slug.</param>
/// <param name="Description">What it is, in a sentence.</param>
/// <param name="Factions">The factions that sell it. Empty for a repeatable augmentation, which every faction sells.</param>
/// <param name="BasePrice">The price before anything raises it.</param>
/// <param name="BaseReputation">The reputation with the selling faction it takes to be allowed to buy it.</param>
/// <param name="Prerequisites">Augmentations that must be installed, or already bought in this run, first.</param>
/// <param name="Effects">What it does: a multiplier per modifier.</param>
/// <param name="Repeatable">Whether it can be bought again and again, each time a little dearer and a little stronger.</param>
public sealed record AugmentationDefinition(
    string Name,
    string Description,
    IReadOnlyList<string> Factions,
    double BasePrice,
    double BaseReputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<ModifierKind, double> Effects,
    bool Repeatable = false);
