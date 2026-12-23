using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<bool> Handle(ApplyRuleCommand command, Actor actor)
    {
        if (command.TriggeringEvent is null)
            return CommandResult<bool>.Rejected("invalid-triggering-event", "A triggering event is required.");

        var rule = EventRules.Find(command.RuleId);
        if (rule is null)
            return CommandResult<bool>.Rejected("rule-not-found", $"Rule '{command.RuleId}' does not exist.");

        if (!rule.Repeatable && state.Chronicle.IsCompleted(rule.Lifetime, rule.Id))
            return CommandResult<bool>.Success(false);
        if (rule.CanApply is not null && !rule.CanApply(state))
            return CommandResult<bool>.Success(false);
        if (rule.Repeatable && FactionRules.GetEligibleInvitations(state).IsEmpty)
            return CommandResult<bool>.Success(false);

        var validation = RuleExecutor.ValidateEffects(state, rule);
        if (!validation.IsSuccess)
            return validation;

        if (!rule.Repeatable)
            state.Chronicle.Complete(rule.Lifetime, rule.Id);
        Emit(new RuleApplied(rule.Id, rule.Lifetime));
        RuleExecutor.ApplyEffects(state, rule, command.TriggeringEvent, Emit);

        return CommandResult<bool>.Success(true);
    }
}
