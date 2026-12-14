using NullByte.Content.Conditions;
using NullByte.Core.Conditions;
using System.Collections.Immutable;

namespace NullByte.Infrastructure.Content;

/// <summary>Maps validated Content condition definitions into Core-owned immutable conditions.</summary>
internal static class ConditionDefinitionMapper
{
    public static GameCondition Map(ConditionDefinition condition) =>
        condition switch
        {
            AllOfConditionDefinition allOf =>
                new AllOfGameCondition(allOf.Conditions!.Select(child => Map(child!)).ToImmutableArray()),
            AnyOfConditionDefinition anyOf =>
                new AnyOfGameCondition(anyOf.Conditions!.Select(child => Map(child!)).ToImmutableArray()),
            NotConditionDefinition not =>
                new NotGameCondition(Map(not.Condition!)),
            CapabilityAvailableConditionDefinition capability =>
                new CapabilityAvailableGameCondition(capability.CapabilityId),
            MilestoneCompletedConditionDefinition milestone =>
                new MilestoneCompletedGameCondition(milestone.MilestoneId),
            ProgramOwnedConditionDefinition program =>
                new ProgramOwnedGameCondition(program.ProgramId),
            DiscoveryReadConditionDefinition discovery =>
                new DiscoveryReadGameCondition(discovery.DiscoveryId),
            DialogueEntryCompletedConditionDefinition entry =>
                new DialogueEntryCompletedGameCondition(entry.EntryId),
            DialogueChoiceRecordedConditionDefinition choice =>
                new DialogueChoiceRecordedGameCondition(choice.EntryId, choice.ReplyId),
            _ => throw new InvalidDataException($"Unsupported condition type '{condition.GetType().Name}'.")
        };
}
