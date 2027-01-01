using NullByte.Core.Contracts;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class EventRuleHandlers
{
    public static CommandResult<bool> Handle(ApplyRuleCommand command, Actor actor, IGameContext context)
    {
        if (command.TriggeringEvent is null)
            return CommandResult<bool>.Rejected("invalid-triggering-event", "A triggering event is required.");

        var rule = context.Content.FindRule(command.RuleId);
        if (rule is null)
            return CommandResult<bool>.Rejected("rule-not-found", $"Rule '{command.RuleId}' does not exist.");

        return RuleExecutor.TryApply(context, rule, command.TriggeringEvent);
    }
}
