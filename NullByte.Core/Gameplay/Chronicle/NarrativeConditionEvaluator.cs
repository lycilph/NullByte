using NullByte.Core.Content;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class NarrativeConditionEvaluator
{
    public static bool Evaluate(
        IChronicleStateView chronicle,
        IProgramStateView programs,
        ProgressionMode mode,
        NarrativeCondition? condition,
        string? activeEntryId = null,
        IReadOnlyList<string>? tentativeReplyIds = null)
    {
        ArgumentNullException.ThrowIfNull(chronicle);
        ArgumentNullException.ThrowIfNull(programs);
        if (condition is null)
            return true;

        return condition switch
        {
            AllOfCondition allOf => allOf.Conditions.All(child =>
                Evaluate(chronicle, programs, mode, child, activeEntryId, tentativeReplyIds)),
            AnyOfCondition anyOf => anyOf.Conditions.Any(child =>
                Evaluate(chronicle, programs, mode, child, activeEntryId, tentativeReplyIds)),
            NotCondition not => !Evaluate(
                chronicle,
                programs,
                mode,
                not.Condition,
                activeEntryId,
                tentativeReplyIds),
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
                mode == ProgressionMode.Freeplay || chronicle.IsUnlocked(capability.CapabilityId),
            ProgramOwnedCondition program =>
                programs.IsOwned(program.ProgramId),
            _ => false
        };
    }
}
