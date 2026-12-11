using System.Collections.Immutable;
using NullByte.Core.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetFactionStateQuery : IGameQuery<FactionStateView>;

public sealed record FactionStateView(ImmutableArray<FactionStandingView> Factions);

public sealed record FactionStandingView(
    string Id,
    string Name,
    string Description,
    bool IsInvited,
    bool IsJoined,
    double Reputation,
    double Favor,
    ImmutableArray<string> WorkKinds);

internal sealed class GetFactionStateQueryHandler(FactionCatalog catalog)
    : IGameQueryHandler<GetFactionStateQuery, FactionStateView>
{
    public FactionStateView Handle(GetFactionStateQuery query, NullByte.Domain.GameState state) =>
        new(catalog.Factions
            .Select(faction => new FactionStandingView(
                faction.Id,
                faction.Name,
                faction.Description,
                state.Factions.IsInvited(faction.Id),
                state.Factions.IsJoined(faction.Id),
                state.Factions.GetReputation(faction.Id),
                state.Factions.GetFavor(faction.Id),
                faction.WorkKinds.Select(kind => kind.ToString()).ToImmutableArray()))
            .ToImmutableArray());
}
