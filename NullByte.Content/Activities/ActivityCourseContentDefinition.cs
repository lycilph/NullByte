namespace NullByte.Content.Activities;

public sealed record ActivityCourseContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public decimal CostPerSecond { get; init; }
    public IReadOnlyDictionary<string, double> ExperiencePerSecond { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> AllowedFacilityIds { get; init; } = [];
}
