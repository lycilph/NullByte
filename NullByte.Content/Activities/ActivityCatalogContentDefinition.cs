namespace NullByte.Content.Activities;

/// <summary>Strongly typed authored activity content. These records are not runtime game models.</summary>
public sealed record ActivityCatalogContentDefinition
{
    public IReadOnlyList<ActivityCourseDefinition> Courses { get; init; } = [];
    public IReadOnlyList<ActivityFacilityDefinition> Facilities { get; init; } = [];
    public IReadOnlyList<ActivityCompanyDefinition> Companies { get; init; } = [];
    public IReadOnlyList<ActivityCrimeDefinition> Crimes { get; init; } = [];
}
