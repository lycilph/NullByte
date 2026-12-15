using NullByte.Core.Conditions;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Domain;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay;

/// <summary>Derives capabilities from the current run, owned programs and completed milestones.</summary>
public sealed class CapabilityAvailability
{
    private readonly ProgramCatalog catalog;

    /// <summary>Authored milestones in catalog order; the index is the progression path position.</summary>
    public ImmutableArray<ProgressionMilestone> Milestones => catalog.Progression.Milestones;

    public CapabilityAvailability(ProgramCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this.catalog = catalog;
    }

    public bool IsDefined(string capabilityId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityId);
        return catalog.Progression.FindCapability(capabilityId) is not null;
    }

    public bool IsAvailable(GameState state, string capabilityId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityId);

        return IsAvailable(state, capabilityId, new HashSet<string>(StringComparer.Ordinal));
    }

    public ImmutableArray<string> GetAvailableCapabilityIds(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return catalog.Progression.Capabilities
            .Where(capability => IsAvailable(state, capability.Id))
            .Select(capability => capability.Id)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public bool IsConditionMet(
        GameState state,
        GameCondition? condition,
        DialogueConditionContext? dialogueContext = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return condition is null ||
               EvaluateCondition(state, condition, new HashSet<string>(StringComparer.Ordinal), dialogueContext);
    }

    public bool IsPurchaseConditionMet(GameState state, GameCondition? condition) =>
        state.Progression.Mode == ProgressionMode.Freeplay || IsConditionMet(state, condition);

    private bool IsAvailable(GameState state, string capabilityId, HashSet<string> evaluating)
    {
        var capability = catalog.Progression.FindCapability(capabilityId);
        if (capability is null)
            return false;

        if (state.Progression.Mode == ProgressionMode.Freeplay)
            return true;

        if (capability.InitiallyAvailable)
            return true;

        if (!evaluating.Add(capabilityId))
            return false;

        try
        {
            if (catalog.Offers.Any(offer =>
                    state.Player.OwnsProgram(offer.Id) &&
                    offer.GrantedCapabilityIds.Contains(capabilityId, StringComparer.Ordinal)))
            {
                return true;
            }

            if (catalog.Progression.Milestones.Any(milestone =>
                    state.Progression.HasCompletedMilestone(milestone.Id) &&
                    milestone.GrantedCapabilityIds.Contains(capabilityId, StringComparer.Ordinal)))
            {
                return true;
            }

            return capability.UnlockCondition is not null &&
                   EvaluateCondition(state, capability.UnlockCondition, evaluating, null);
        }
        finally
        {
            evaluating.Remove(capabilityId);
        }
    }

    private bool EvaluateCondition(
        GameState state,
        GameCondition condition,
        HashSet<string> evaluating,
        DialogueConditionContext? dialogueContext) =>
        condition switch
        {
            AllOfGameCondition allOf => allOf.Conditions.All(child => EvaluateCondition(state, child, evaluating, dialogueContext)),
            AnyOfGameCondition anyOf => anyOf.Conditions.Any(child => EvaluateCondition(state, child, evaluating, dialogueContext)),
            NotGameCondition not => !EvaluateCondition(state, not.Condition, evaluating, dialogueContext),
            CapabilityAvailableGameCondition capability => IsAvailable(state, capability.CapabilityId, evaluating),
            MilestoneCompletedGameCondition milestone => state.Progression.HasCompletedMilestone(milestone.MilestoneId),
            ProgramOwnedGameCondition program => state.Player.OwnsProgram(program.ProgramId),
            DialogueEntryCompletedGameCondition entry => state.DialogueHistory.IsEntryCompleted(entry.EntryId),
            DialogueChoiceRecordedGameCondition choice =>
                state.DialogueHistory.GetCommittedReplyIds(choice.EntryId)
                    .Any(replyId => replyId.Equals(choice.ReplyId, StringComparison.Ordinal)) ||
                (dialogueContext is not null &&
                 dialogueContext.EntryId.Equals(choice.EntryId, StringComparison.Ordinal) &&
                 dialogueContext.SelectedReplyIds.Contains(choice.ReplyId)),
            // Discovery state is introduced by a later narrative runtime increment.
            DiscoveryReadGameCondition => false,
            _ => false
        };
}
