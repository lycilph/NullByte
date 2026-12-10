namespace NullByte.Content.Activities;

/// <summary>Strongly typed authored activity content. These records are not runtime game models.</summary>
public sealed record ActivityCatalogContentDefinition
{
    public IReadOnlyList<ActivityCourseContentDefinition> Courses { get; init; } = [];
    public IReadOnlyList<ActivityFacilityContentDefinition> Facilities { get; init; } = [];
    public IReadOnlyList<ActivityCompanyContentDefinition> Companies { get; init; } = [];
    public IReadOnlyList<ActivityCrimeContentDefinition> Crimes { get; init; } = [];
}
