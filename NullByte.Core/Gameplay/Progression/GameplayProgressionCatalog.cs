using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

/// <summary>Immutable runtime projection of authored capabilities, systems and fact-triggered milestones.</summary>
public sealed record GameplayProgressionCatalog(
    ImmutableArray<ProgressionCapability> Capabilities,
    ImmutableArray<ProgressionSystem> Systems,
    ImmutableArray<ProgressionMilestone> Milestones)
{
    public static GameplayProgressionCatalog Empty { get; } = new([], [], []);

    public ProgressionCapability? FindCapability(string id) =>
        !string.IsNullOrWhiteSpace(id)
            ? Capabilities.FirstOrDefault(capability => capability.Id.Equals(id, StringComparison.Ordinal))
            : null;

    public ProgressionMilestone? FindMilestone(string id) =>
        !string.IsNullOrWhiteSpace(id)
            ? Milestones.FirstOrDefault(milestone => milestone.Id.Equals(id, StringComparison.Ordinal))
            : null;
}

public sealed record ProgressionCapability(
    string Id,
    string Name,
    string Description,
    bool InitiallyAvailable,
    GameCondition? UnlockCondition);

public sealed record ProgressionSystem(
    string Id,
    string Name,
    string Description,
    ImmutableArray<string> CapabilityIds);

public sealed record ProgressionMilestone(
    string Id,
    string Name,
    string Description,
    string FactId,
    ImmutableArray<FactPayloadFilter> Filters,
    ImmutableArray<string> GrantedCapabilityIds);
