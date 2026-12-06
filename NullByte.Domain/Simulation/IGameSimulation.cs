using NullByte.Domain.Facts;

namespace NullByte.Domain.Simulation;

/// <summary>
/// Advances the domain state by one explicit simulation duration and returns
/// the meaningful facts produced by that step.
/// </summary>
public interface IGameSimulation
{
    IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime);
}
