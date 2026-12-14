using System.Collections.Immutable;

namespace NullByte.Core.Conditions;

public abstract record GameCondition;

public sealed record AllOfGameCondition(ImmutableArray<GameCondition> Conditions) : GameCondition;

public sealed record AnyOfGameCondition(ImmutableArray<GameCondition> Conditions) : GameCondition;

public sealed record NotGameCondition(GameCondition Condition) : GameCondition;

public sealed record CapabilityAvailableGameCondition(string CapabilityId) : GameCondition;

public sealed record MilestoneCompletedGameCondition(string MilestoneId) : GameCondition;

public sealed record ProgramOwnedGameCondition(string ProgramId) : GameCondition;

public sealed record DiscoveryReadGameCondition(string DiscoveryId) : GameCondition;

public sealed record DialogueEntryCompletedGameCondition(string EntryId) : GameCondition;

public sealed record DialogueChoiceRecordedGameCondition(string EntryId, string ReplyId) : GameCondition;
