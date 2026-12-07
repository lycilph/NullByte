using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime.Simulation;

/// <summary>
/// The facts and events staged for one publication boundary. Facts are validated on entry.
/// </summary>
internal sealed class TickBuffer
{
    public List<IGameFact> Facts { get; } = [];

    public List<GameEvent> Events { get; } = [];

    public void AddFact(IGameFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);

        if (string.IsNullOrWhiteSpace(fact.Id))
            throw new InvalidOperationException("A simulation fact must have a stable identifier.");

        Facts.Add(fact);
    }
}
