using System.Collections.Immutable;

namespace NullByte.Core.Content;

public abstract record NarrativeCondition;

public sealed record AllOfCondition(ImmutableArray<NarrativeCondition> Conditions) : NarrativeCondition;

public sealed record AnyOfCondition(ImmutableArray<NarrativeCondition> Conditions) : NarrativeCondition;

public sealed record NotCondition(NarrativeCondition Condition) : NarrativeCondition;

public sealed record MilestoneCompletedCondition(string MilestoneId) : NarrativeCondition;

public sealed record DialogueEntryCompletedCondition(string EntryId) : NarrativeCondition;

public sealed record DialogueChoiceRecordedCondition(string EntryId, string ReplyId) : NarrativeCondition;

public sealed record DiscoveryReadCondition(string DiscoveryId) : NarrativeCondition;

public sealed record CapabilityAvailableCondition(string CapabilityId) : NarrativeCondition;

public sealed record ProgramOwnedCondition(string ProgramId) : NarrativeCondition;

public sealed record FactionInvitationEligibleCondition : NarrativeCondition;
