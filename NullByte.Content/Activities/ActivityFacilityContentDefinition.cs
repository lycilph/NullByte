namespace NullByte.Content.Activities;

public sealed record ActivityFacilityContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public double ExperienceMultiplier { get; init; }
    public decimal CostMultiplier { get; init; }
}
