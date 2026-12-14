using System.Collections.Immutable;
using NullByte.Core.Conditions;
using NullByte.Domain;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

/// <summary>Derives capabilities from the current run, owned programs and completed milestones.</summary>
public sealed class CapabilityAvailability
{
    private readonly ProgramCatalog catalog;

    public CapabilityAvailability(ProgramCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this.catalog = catalog;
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

    public bool IsConditionMet(GameState state, GameCondition? condition)
    {
        ArgumentNullException.ThrowIfNull(state);
        return condition is null ||
               EvaluateCondition(state, condition, new HashSet<string>(StringComparer.Ordinal));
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
                   EvaluateCondition(state, capability.UnlockCondition, evaluating);
        }
        finally
        {
            evaluating.Remove(capabilityId);
        }
    }

    private bool EvaluateCondition(GameState state, GameCondition condition, HashSet<string> evaluating) =>
        condition switch
        {
            AllOfGameCondition allOf => allOf.Conditions.All(child => EvaluateCondition(state, child, evaluating)),
            AnyOfGameCondition anyOf => anyOf.Conditions.Any(child => EvaluateCondition(state, child, evaluating)),
            NotGameCondition not => !EvaluateCondition(state, not.Condition, evaluating),
            CapabilityAvailableGameCondition capability => IsAvailable(state, capability.CapabilityId, evaluating),
            MilestoneCompletedGameCondition milestone => state.Progression.HasCompletedMilestone(milestone.MilestoneId),
            ProgramOwnedGameCondition program => state.Player.OwnsProgram(program.ProgramId),
            // Discovery and dialogue state are introduced by the narrative runtime increment.
            DiscoveryReadGameCondition or DialogueEntryCompletedGameCondition or DialogueChoiceRecordedGameCondition => false,
            _ => false
        };
}
