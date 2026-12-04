namespace NullByte.Domain.Simulation;

/// <summary>
/// Advances the domain state by one explicit simulation duration.
/// </summary>
public interface IGameSimulation
{
    void Advance(GameState state, TimeSpan elapsedTime);
}
