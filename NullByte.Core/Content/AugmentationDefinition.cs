using NullByte.Core.Gameplay.Augmentations;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record AugmentationDefinition(
    string Id,
    string Name,
    string Description,
    ImmutableArray<string> SellerFactionIds,
    decimal BasePrice,
    double BaseReputation,
    ImmutableArray<string> Prerequisites,
    ImmutableDictionary<AugmentationModifier, double> Effects,
    bool Repeatable = false);
