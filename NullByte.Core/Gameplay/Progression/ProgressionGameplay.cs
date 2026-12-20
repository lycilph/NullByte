using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Progression;

public sealed record ApplyRuleCommand(string RuleId, GameEvent TriggeringEvent) : ICommand<bool>;

public sealed record MarkNarrativeSeenCommand(long EntryId) : ICommand<bool>;

public sealed record RuleApplied(string RuleId, ProgressionScope Scope) : GameEvent;

public sealed record NarrativeEntryAdded(
    long EntryId,
    string DefinitionId,
    string Text,
    ProgressionScope Scope) : GameEvent;

public sealed record UnlockGranted(string UnlockId, ProgressionScope Scope) : GameEvent;
