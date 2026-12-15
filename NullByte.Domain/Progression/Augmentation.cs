namespace NullByte.Domain.Progression;

public sealed record Augmentation(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> FactionIds,
    decimal BasePrice,
    double BaseReputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<AugmentationEffectKind, double> Effects,
    bool Repeatable = false);
