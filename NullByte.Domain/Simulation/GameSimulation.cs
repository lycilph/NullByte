using NullByte.Domain.Facts;

namespace NullByte.Domain.Simulation;

/// <summary>
/// Coordinates domain simulation for one fixed-duration step.
/// </summary>
/// <remarks>
/// This is the domain entry point called by the application game loop. No gameplay
/// systems are registered yet; mechanics will be introduced here in focused increments.
/// </remarks>
public sealed class GameSimulation : IGameSimulation
{
    public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (elapsedTime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedTime),
                "Simulation duration must be positive.");
        }

        return Array.Empty<IGameFact>();
    }
}
