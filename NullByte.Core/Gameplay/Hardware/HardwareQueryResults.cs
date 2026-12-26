using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

public sealed record HardwareCatalogQueryResult(ImmutableArray<HardwareOfferQueryResult> Offers);

public sealed record HardwareOfferQueryResult(
    string Id,
    string Name,
    string Description,
    decimal Price,
    HardwareOwnershipScope OwnershipScope,
    ImmutableArray<string> Prerequisites,
    ImmutableArray<HardwareEffect> Effects,
    bool IsOwned,
    HardwareAvailability Availability);
