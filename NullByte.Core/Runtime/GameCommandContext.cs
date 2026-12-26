using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;

namespace NullByte.Core.Runtime;

internal sealed class GameCommandContext(
    GameState state,
    GameSetup setup,
    GameClock clock,
    Action<GameEvent> emit,
    Func<PrestigeResetResult> prestige)
    : GameMutableContextBase(state, setup, clock, emit), IGameCommandContext
{
    public PrestigeResetResult Prestige() => prestige();
}
