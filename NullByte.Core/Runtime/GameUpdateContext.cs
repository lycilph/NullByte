using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;

namespace NullByte.Core.Runtime;

internal sealed class GameUpdateContext(
    GameState state,
    GameSetup setup,
    GameClock clock,
    Action<GameEvent> emit,
    TimeSpan fixedStep)
    : GameMutableContextBase(state, setup, clock, emit), IGameUpdateContext
{
    public TimeSpan FixedStep { get; } = fixedStep;
}
