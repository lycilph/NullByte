using NullByte.Core.Gameplay.Player;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private PlayerProfileView Handle(GetPlayerProfileQuery query) => new(
        state.Player.Money,
        state.Player.HomeServer,
        state.Player.CurrentServer,
        state.Player.CurrentDirectory,
        state.Player.GetHackingLevel(state.Balance),
        state.Player.HackingExperience,
        state.Player.DiscoveredServers.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray());
}
