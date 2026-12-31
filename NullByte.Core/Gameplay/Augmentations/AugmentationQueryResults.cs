using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

public sealed record AugmentationCatalogQueryResult(
    ImmutableArray<AugmentationOfferQueryResult> Offers,
    ImmutableArray<string> Queued,
    ImmutableArray<InstalledAugmentationQueryResult> Installed,
    int InstallCount)
{
    public ImmutableDictionary<string, double> FavorBeforeInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    public ImmutableDictionary<string, double> FavorAfterInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    public ImmutableDictionary<string, int> InstalledAfterInstallation { get; init; } =
        ImmutableDictionary<string, int>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
}

public sealed record AugmentationOfferQueryResult(
    string Id,
    string Name,
    string Description,
    string SellerFactionId,
    decimal Price,
    double ReputationRequired,
    bool Repeatable,
    AugmentationAvailability Availability,
    ImmutableArray<string> Prerequisites,
    ImmutableArray<AugmentationEffectQueryResult> Effects,
    int InstalledLevel,
    int QueuedCount,
    ImmutableArray<string> SellerFactionIds);

public sealed record AugmentationEffectQueryResult(
    AugmentationModifier Modifier,
    double Multiplier);

public sealed record InstalledAugmentationQueryResult(string Id, int Level);
