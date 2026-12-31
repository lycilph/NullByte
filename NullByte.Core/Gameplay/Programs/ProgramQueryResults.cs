using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Programs;

public sealed record ProgramCatalogQueryResult(ImmutableArray<ProgramOfferQueryResult> Offers);

public sealed record ProgramOfferQueryResult(
    string Id,
    string Name,
    string Description,
    string Tagline,
    ProgramCategory Category,
    decimal Price,
    ImmutableArray<ProgramEffect> Effects,
    bool IsOwned,
    ProgramAvailability Availability);
