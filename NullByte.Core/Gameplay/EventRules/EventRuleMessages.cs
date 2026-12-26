using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.EventRules;

public sealed record ApplyRuleCommand(string RuleId, GameEvent TriggeringEvent) : ICommand<bool>;

public sealed record RuleApplied(string RuleId, Lifetime Lifetime) : GameEvent;
