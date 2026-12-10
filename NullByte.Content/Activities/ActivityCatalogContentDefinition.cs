namespace NullByte.Content.Activities;

/// <summary>Strongly typed authored activity content. These records are not runtime game models.</summary>
public sealed record ActivityCatalogContentDefinition
{
    public IReadOnlyList<ActivityCourseContentDefinition> Courses { get; init; } = [];
    public IReadOnlyList<ActivityFacilityContentDefinition> Facilities { get; init; } = [];
    public IReadOnlyList<ActivityCompanyContentDefinition> Companies { get; init; } = [];
    public IReadOnlyList<ActivityCrimeContentDefinition> Crimes { get; init; } = [];
}

public sealed record ActivityCourseContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public decimal CostPerSecond { get; init; }
    public IReadOnlyDictionary<string, double> ExperiencePerSecond { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> AllowedFacilityIds { get; init; } = [];
}

public sealed record ActivityFacilityContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public double ExperienceMultiplier { get; init; }
    public decimal CostMultiplier { get; init; }
}

public sealed record ActivityCompanyContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityCareerContentDefinition> Careers { get; init; } = [];
}

public sealed record ActivityCareerContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityRankContentDefinition> Ranks { get; init; } = [];
}

public sealed record ActivityRankContentDefinition
{
    public string Title { get; init; } = string.Empty;
    public double SalaryPerSecond { get; init; }
    public double ReputationPerSecond { get; init; }
    public double RequiredReputation { get; init; }
    public IReadOnlyDictionary<string, int> RequiredLevels { get; init; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> ExperiencePerSecond { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> ReputationWeights { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public double ReputationSkillFloor { get; init; }
}

public sealed record ActivityCrimeContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public double DurationSeconds { get; init; }
    public decimal Money { get; init; }
    public double Difficulty { get; init; }
    public IReadOnlyDictionary<string, double> Experience { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> SuccessWeights { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
}
