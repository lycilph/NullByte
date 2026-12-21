using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

public enum HardwareAvailability
{
    Available,
    AlreadyOwned,
    MissingPrerequisites,
    InsufficientFunds
}

public sealed record PurchaseHardwareCommand(string HardwareId) : ICommand<HardwarePurchaseResult>;

public sealed record HardwarePurchaseResult(
    string HardwareId,
    decimal Price,
    HardwareOwnershipScope OwnershipScope);

public sealed record GetHardwareCatalogQuery : IQuery<HardwareCatalogView>;

public sealed record HardwareCatalogView(ImmutableArray<HardwareOfferView> Offers);

public sealed record HardwareOfferView(
    string Id,
    string Name,
    string Description,
    decimal Price,
    HardwareOwnershipScope OwnershipScope,
    ImmutableArray<string> Prerequisites,
    ImmutableArray<HardwareEffect> Effects,
    bool IsOwned,
    HardwareAvailability Availability);

public sealed record HardwarePurchased(
    string HardwareId,
    decimal Price,
    HardwareOwnershipScope OwnershipScope) : GameEvent;

public sealed record HardwareView(
    ImmutableArray<string> OwnedHardwareIds,
    ImmutableArray<string> PresentationUnlockIds);
