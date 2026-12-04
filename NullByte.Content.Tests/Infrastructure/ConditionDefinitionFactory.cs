using NullByte.Content.Conditions;

namespace NullByte.Content.Tests.Infrastructure;

public static class ConditionDefinitionFactory
{
    public static CapabilityAvailableConditionDefinition CreateCapabilityAvailable(string capabilityId = "network.scan") =>
        new() { CapabilityId = capabilityId };

    public static MilestoneCompletedConditionDefinition CreateMilestoneCompleted(string milestoneId = "intro.complete") =>
        new() { MilestoneId = milestoneId };

    public static AllOfConditionDefinition CreateAllOf(params ConditionDefinition?[] conditions) =>
        new() { Conditions = conditions };

    public static AnyOfConditionDefinition CreateAnyOf(params ConditionDefinition?[] conditions) =>
        new() { Conditions = conditions };
}
