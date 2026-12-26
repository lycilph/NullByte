using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class EventRuleFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<ApplyRuleCommand, bool>(
            new DelegateCommandHandler<ApplyRuleCommand, bool>(EventRuleHandlers.Handle));
    }
}
