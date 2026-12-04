namespace NullByte.Content.Progression;

/// <summary>
/// Root of authored progression content. IDs are unique across all progression definition kinds.
/// </summary>
public sealed record ProgressionContentDefinition
{
    public IReadOnlyList<CapabilityDefinition?>? Capabilities { get; init; } = [];
    public IReadOnlyList<SystemDefinition?>? Systems { get; init; } = [];
    public IReadOnlyList<MilestoneDefinition?>? Milestones { get; init; } = [];
    public IReadOnlyList<ProgramDefinition?>? Programs { get; init; } = [];
}
