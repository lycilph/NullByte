using NullByte.Core.Contracts;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

public enum AugmentationAvailability
{
    Available,
    AlreadyOwned,
    NeedsFactionMembership,
    MissingPrerequisites,
    NeedsReputation,
    NeedsMoney
}

public sealed record PurchaseAugmentationCommand(
    string AugmentationId,
    string? FactionId = null) : ICommand<AugmentationPurchaseResult>;

public sealed record AugmentationPurchaseResult(
    string AugmentationId,
    string FactionId,
    decimal Price);

public sealed record InstallAugmentationsCommand : ICommand<AugmentationInstallResult>;

public sealed record AugmentationInstallResult(
    ImmutableArray<string> Installed,
    int InstallCount);

public sealed record GetAugmentationCatalogQuery : IQuery<AugmentationCatalogView>;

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

public sealed record AugmentationPurchased(
    string AugmentationId,
    string FactionId,
    decimal Price) : GameEvent;

public sealed record AugmentationInstalled(
    string AugmentationId,
    int Level) : GameEvent;

public sealed record PrestigeCompleted(int InstallCount) : GameEvent;
