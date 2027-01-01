using NullByte.Core.Content;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class NarrativeConditionEvaluator
{
    public static bool Evaluate(
        IChronicleStateView chronicle,
        IProgramStateView programs,
        GameMode mode,
        NarrativeCondition? condition,
        string? activeEntryId = null,
        IReadOnlyList<string>? tentativeReplyIds = null,
        Func<bool>? factionInvitationEligible = null)
    {
        ArgumentNullException.ThrowIfNull(chronicle);
        ArgumentNullException.ThrowIfNull(programs);
        if (condition is null)
            return true;

        return condition switch
        {
            AllOfCondition allOf => allOf.Conditions.All(child =>
                Evaluate(chronicle, programs, mode, child, activeEntryId, tentativeReplyIds, factionInvitationEligible)),
            AnyOfCondition anyOf => anyOf.Conditions.Any(child =>
                Evaluate(chronicle, programs, mode, child, activeEntryId, tentativeReplyIds, factionInvitationEligible)),
            NotCondition not => !Evaluate(
                chronicle,
                programs,
                mode,
                not.Condition,
                activeEntryId,
                tentativeReplyIds,
                factionInvitationEligible),
            MilestoneCompletedCondition milestone =>
                chronicle.IsRuleCompleted(Lifetime.Run, milestone.MilestoneId),
            DialogueEntryCompletedCondition completed =>
                chronicle.IsDialogueEntryCompleted(completed.EntryId),
            DialogueChoiceRecordedCondition choice =>
                chronicle.HasRecordedChoice(choice.EntryId, choice.ReplyId) ||
                (activeEntryId is not null &&
                 tentativeReplyIds is not null &&
                 string.Equals(activeEntryId, choice.EntryId, StringComparison.OrdinalIgnoreCase) &&
                 tentativeReplyIds.Any(replyId =>
                     string.Equals(replyId, choice.ReplyId, StringComparison.OrdinalIgnoreCase))),
            DiscoveryReadCondition discovery =>
                chronicle.IsDiscoveryRecorded(discovery.DiscoveryId),
            CapabilityAvailableCondition capability =>
                mode == GameMode.Freeplay || chronicle.IsUnlocked(capability.CapabilityId),
            ProgramOwnedCondition program =>
                programs.IsOwned(program.ProgramId),
            FactionInvitationEligibleCondition => factionInvitationEligible?.Invoke() == true,
            _ => false
        };
    }
}
