using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetPlayerProfileQuery : IGameQuery<PlayerProfileView>;

internal sealed class GetPlayerProfileQueryHandler : IGameQueryHandler<GetPlayerProfileQuery, PlayerProfileView>
{
    public PlayerProfileView Handle(GetPlayerProfileQuery query, NullByte.Domain.GameState state) =>
        new(
            state.Player.HomeServerId?.Value,
            state.Player.CurrentServerId?.Value,
            state.Player.CurrentDirectory,
            state.Player.DiscoveredServerIds.Select(id => id.Value).Order().ToImmutableArray());
}
