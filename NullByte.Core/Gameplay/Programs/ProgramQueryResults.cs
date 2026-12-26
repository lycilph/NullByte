using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Programs;

public sealed record ProgramCatalogQueryResult(ImmutableArray<ProgramOfferQueryResult> Offers);

public sealed record ProgramOfferQueryResult(
    string Id,
    string Name,
    string Description,
    decimal Price,
    ImmutableArray<ProgramEffect> Effects,
    bool IsOwned,
    ProgramAvailability Availability);
