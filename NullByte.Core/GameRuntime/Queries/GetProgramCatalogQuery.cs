using NullByte.Core.Gameplay.Catalogs;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetProgramCatalogQuery : IGameQuery<ImmutableArray<ProgramListingView>>;

internal sealed class GetProgramCatalogQueryHandler(ProgramCatalog catalog) : IGameQueryHandler<GetProgramCatalogQuery, ImmutableArray<ProgramListingView>>
{
    public ImmutableArray<ProgramListingView> Handle(GetProgramCatalogQuery query, NullByte.Domain.GameState state) =>
        catalog.Offers.Select(offer => new ProgramListingView(
            offer.Id, offer.Name, offer.Description, offer.Price, state.Player.OwnsProgram(offer.Id))).ToImmutableArray();
}
