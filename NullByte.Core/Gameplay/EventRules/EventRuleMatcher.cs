using NullByte.Core.Content;
using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.EventRules;

internal static class EventRuleMatcher
{
    public static bool Matches(EventRuleDefinition rule, GameEvent triggeringEvent)
    {
        foreach (var trigger in rule.Triggers)
        {
            if (Matches(trigger, triggeringEvent))
                return true;
        }

        return false;
    }

    public static bool Matches(EventTriggerDefinition trigger, GameEvent triggeringEvent)
    {
        if (!EventCatalogue.TryGetEventId(triggeringEvent, out var eventId) ||
            !string.Equals(eventId, trigger.Event, StringComparison.Ordinal))
        {
            return false;
        }

        if (trigger.Filters.IsDefaultOrEmpty)
            return true;

        foreach (var filter in trigger.Filters)
        {
            if (!EventCatalogue.TryReadProperty(triggeringEvent, eventId, filter.Property, out var actual) ||
                !MatchesFilter(filter, actual))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesFilter(EventFilterDefinition filter, RuleFilterValue actual)
    {
        switch (filter.Operator)
        {
            case RuleFilterOperator.Equals:
                return filter.Value is not null && EqualsValue(actual, filter.Value, filter.Comparison);
            case RuleFilterOperator.NotEquals:
                return filter.Value is not null && !EqualsValue(actual, filter.Value, filter.Comparison);
            case RuleFilterOperator.In:
                return !filter.Values.IsDefaultOrEmpty &&
                    filter.Values.Any(value => EqualsValue(actual, value, filter.Comparison));
            case RuleFilterOperator.GreaterThan:
                return CompareNumeric(actual, filter.Value) is > 0;
            case RuleFilterOperator.GreaterThanOrEqual:
                return CompareNumeric(actual, filter.Value) is >= 0;
            case RuleFilterOperator.LessThan:
                return CompareNumeric(actual, filter.Value) is < 0;
            case RuleFilterOperator.LessThanOrEqual:
                return CompareNumeric(actual, filter.Value) is <= 0;
            default:
                return false;
        }
    }

    private static bool EqualsValue(
        RuleFilterValue actual,
        RuleFilterValue expected,
        RuleStringComparison? comparison)
    {
        return (actual, expected) switch
        {
            (RuleBooleanFilterValue left, RuleBooleanFilterValue right) => left.Value == right.Value,
            (RuleNumberFilterValue left, RuleNumberFilterValue right) => left.Value == right.Value,
            (RuleStringFilterValue left, RuleStringFilterValue right) =>
                string.Equals(left.Value, right.Value, ToStringComparison(comparison)),
            _ => false
        };
    }

    private static int? CompareNumeric(RuleFilterValue? actual, RuleFilterValue? expected)
    {
        if (actual is RuleNumberFilterValue left && expected is RuleNumberFilterValue right)
            return left.Value.CompareTo(right.Value);
        return null;
    }

    private static StringComparison ToStringComparison(RuleStringComparison? comparison) =>
        comparison == RuleStringComparison.OrdinalIgnoreCase
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
}
