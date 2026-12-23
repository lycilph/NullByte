using NullByte.Core.Gameplay.Hardware;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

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

public sealed record HardwareView(
    ImmutableArray<string> OwnedHardwareIds,
    ImmutableArray<string> PresentationUnlockIds);
