using NullByte.Core.GameRuntime.Simulation;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Progression;

namespace NullByte.Core.Narrative;

/// <summary>Records authored file discoveries from successful player-facing file reads.</summary>
public sealed class NarrativeDiscoveryFactsProcessor : IFactsProcessor
{
    private readonly NarrativeCatalog catalog;
    private readonly NarrativeDeliveryQueue queue;

    public NarrativeDiscoveryFactsProcessor(NarrativeCatalog catalog, NarrativeDeliveryQueue queue)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(queue);
        this.catalog = catalog;
        this.queue = queue;
    }

    public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(context);

        foreach (var fact in facts)
        {
            if (fact is not FileReadFact fileRead)
                continue;

            var discovery = catalog.Discoveries.FirstOrDefault(item =>
                item.Hostname.Equals(fileRead.Hostname, StringComparison.OrdinalIgnoreCase) &&
                item.Path.Equals(fileRead.Path, StringComparison.Ordinal));

            if (discovery is null)
                continue;

            queue.RecordDiscovery(
                discovery,
                suppressDelivery: state.Progression.Mode == ProgressionMode.Freeplay);
        }
    }
}
