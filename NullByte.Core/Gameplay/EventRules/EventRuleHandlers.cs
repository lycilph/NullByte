using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class EventRuleHandlers
{
    public static CommandResult<bool> Handle(ApplyRuleCommand command, Actor actor, IGameCommandContext context)
    {
        if (command.TriggeringEvent is null)
            return CommandResult<bool>.Rejected("invalid-triggering-event", "A triggering event is required.");

        var rule = EventRules.Find(command.RuleId);
        if (rule is null)
            return CommandResult<bool>.Rejected("rule-not-found", $"Rule '{command.RuleId}' does not exist.");

        if (!rule.Repeatable && context.Chronicle.IsCompleted(rule.Lifetime, rule.Id))
            return CommandResult<bool>.Success(false);
        if (rule.CanApply is not null && !rule.CanApply(context))
            return CommandResult<bool>.Success(false);
        if (rule.Repeatable && context.Factions.GetEligibleInvitations(RequirementRules.From(context)).IsEmpty)
            return CommandResult<bool>.Success(false);

        var validation = RuleExecutor.ValidateEffects(context, rule);
        if (!validation.IsSuccess)
            return validation;

        if (!rule.Repeatable)
            context.Chronicle.Complete(rule.Lifetime, rule.Id);
        context.Emit(new RuleApplied(rule.Id, rule.Lifetime));
        RuleExecutor.ApplyEffects(context, rule, command.TriggeringEvent);

        return CommandResult<bool>.Success(true);
    }
}
