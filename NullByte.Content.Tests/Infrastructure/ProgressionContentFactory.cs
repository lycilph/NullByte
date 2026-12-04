using NullByte.Content.Conditions;
using NullByte.Content.Progression;

namespace NullByte.Content.Tests.Infrastructure;

public static class ProgressionContentFactory
{
    public static CapabilityDefinition CreateCapability(string id = "network.scan", ConditionDefinition? unlockCondition = null) =>
        new()
        {
            Id = id,
            Name = "Network scan",
            Description = "Discover connected hosts.",
            UnlockCondition = unlockCondition
        };

    public static SystemDefinition CreateSystem(string id = "network", params string[] capabilityIds) =>
        new()
        {
            Id = id,
            Name = "Network",
            Description = "Network capabilities.",
            CapabilityIds = capabilityIds
        };

    public static MilestoneDefinition CreateMilestone(string id = "tutorial.scan", string factId = "network.scan.completed") =>
        new()
        {
            Id = id,
            Name = "First scan",
            Description = "The player completes a network scan.",
            FactId = factId
        };

    public static ProgramDefinition CreateProgram(
        string id = "program.scan",
        params string[] grantedCapabilityIds) =>
        new()
        {
            Id = id,
            Name = "Network scanner",
            Description = "A tool for scanning networks.",
            Price = 1_000,
            GrantedCapabilityIds = grantedCapabilityIds.Length == 0 ? ["network.scan"] : grantedCapabilityIds
        };

    public static ProgressionContentDefinition CreateProgression() =>
        new()
        {
            Capabilities = [CreateCapability()],
            Systems = [CreateSystem("network", "network.scan")],
            Milestones = [CreateMilestone()]
        };
}
