using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Progression;

namespace NullByte.Core.Narrative;

/// <summary>Queues newly eligible dialogue Scenes without consuming them on presentation.</summary>
public sealed class DialogueSceneEligibilityFactsProcessor : IFactsProcessor
{
    private readonly NarrativeCatalog catalog;
    private readonly CapabilityAvailability capabilities;

    public DialogueSceneEligibilityFactsProcessor(
        NarrativeCatalog catalog,
        CapabilityAvailability capabilities)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(capabilities);
        this.catalog = catalog;
        this.capabilities = capabilities;
    }

    public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Progression.Mode == ProgressionMode.Freeplay)
            return;

        // Evaluate all candidates before mutating history, so a failed condition evaluation
        // cannot leave only part of this eligibility pass applied.
        var eligibleScenes = catalog.DialogueEntries
            .Where(entry =>
                entry.Kind == DialogueEntryKind.Scene &&
                !state.DialogueHistory.IsEntryCompleted(entry.Id) &&
                !state.DialogueHistory.IsScenePending(entry.Id) &&
                capabilities.IsConditionMet(state, entry.Requirements))
            .ToArray();

        foreach (var scene in eligibleScenes)
        {
            if (!state.DialogueHistory.MarkScenePending(scene.Id))
                continue;

            context.PublishEvent(sequence =>
                new DialogueSceneBecamePendingEvent(sequence, scene.Id, scene.PendingNotice));
        }
    }
}
