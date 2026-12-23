using NullByte.Core.Gameplay.Augmentations;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record AugmentationCatalogView(
    ImmutableArray<AugmentationOfferView> Offers,
    ImmutableArray<string> Queued,
    ImmutableArray<InstalledAugmentationView> Installed,
    int InstallCount)
{
    public ImmutableDictionary<string, double> FavorBeforeInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    public ImmutableDictionary<string, double> FavorAfterInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
}

public sealed record AugmentationOfferView(
    string Id,
    string Name,
    string Description,
    string SellerFactionId,
    decimal Price,
    double ReputationRequired,
    bool Repeatable,
    AugmentationAvailability Availability,
    ImmutableArray<string> Prerequisites,
    ImmutableArray<AugmentationEffectView> Effects,
    int InstalledLevel,
    int QueuedCount);

public sealed record AugmentationEffectView(
    AugmentationModifier Modifier,
    double Multiplier);

public sealed record InstalledAugmentationView(string Id, int Level);
