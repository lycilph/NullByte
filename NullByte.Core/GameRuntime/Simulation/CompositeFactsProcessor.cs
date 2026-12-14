using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime.Simulation;

/// <summary>Runs fact consequence processors in the supplied order on the game owner thread.</summary>
public sealed class CompositeFactsProcessor(params IFactsProcessor[] processors) : IFactsProcessor
{
    private readonly IFactsProcessor[] processors = Validate(processors);

    public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(context);

        foreach (var processor in processors)
            processor.Process(state, facts, context);
    }

    private static IFactsProcessor[] Validate(IFactsProcessor[] processors)
    {
        ArgumentNullException.ThrowIfNull(processors);
        if (processors.Any(processor => processor is null))
            throw new ArgumentException("Fact processors cannot contain null entries.", nameof(processors));
        return [.. processors];
    }
}
