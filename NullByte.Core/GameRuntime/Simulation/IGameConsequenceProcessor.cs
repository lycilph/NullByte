using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime.Simulation;

/// <summary>
/// Evaluates the transient facts produced by commands and one simulation step.
/// Implementations run synchronously on the game-state owner thread.
/// </summary>
public interface IGameConsequenceProcessor
{
    void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context);
}
