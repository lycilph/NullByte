using NullByte.Core.Gameplay.Programs;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record ProgramCatalogView(ImmutableArray<ProgramOfferView> Offers);

public sealed record ProgramOfferView(
    string Id,
    string Name,
    string Description,
    decimal Price,
    ImmutableArray<ProgramEffect> Effects,
    bool IsOwned,
    ProgramAvailability Availability);
