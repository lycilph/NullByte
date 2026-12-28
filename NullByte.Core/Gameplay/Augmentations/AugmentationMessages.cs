using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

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

public sealed record GetAugmentationCatalogQuery : IQuery<AugmentationCatalogQueryResult>;

public sealed record AugmentationPurchased(
    string AugmentationId,
    string FactionId,
    decimal Price) : GameEvent;

public sealed record AugmentationInstalled(
    string AugmentationId,
    int Level) : GameEvent;

public sealed record PrestigeCompleted(int InstallCount, int ScriptNextPid = 0) : GameEvent;
