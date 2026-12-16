using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Core port for obtaining the authored, immutable activity definitions.</summary>
public interface IActivityCatalogProvider
{
    ActivityCatalogDefinition Load();
}

public sealed record ActivityCatalogDefinition(ImmutableArray<ActivityCourseDefinition> Courses, ImmutableArray<ActivityFacilityDefinition> Facilities, ImmutableArray<ActivityCompanyDefinition> Companies, ImmutableArray<ActivityCrimeDefinition> Crimes);
public sealed record ActivityCourseDefinition(string Id, string Kind, decimal CostPerSecond, ImmutableDictionary<string, double> ExperiencePerSecond, ImmutableArray<string> AllowedFacilityIds = default);
public sealed record ActivityFacilityDefinition(string Id, string Kind, double ExperienceMultiplier, decimal CostMultiplier);
public sealed record ActivityRankDefinition(string Title, double SalaryPerSecond, double ReputationPerSecond, double RequiredReputation, ImmutableDictionary<string, int> RequiredLevels, ImmutableDictionary<string, double> ExperiencePerSecond, ImmutableDictionary<string, double> ReputationWeights, double ReputationSkillFloor);
public sealed record ActivityCareerDefinition(string Id, ImmutableArray<ActivityRankDefinition> Ranks);
public sealed record ActivityCompanyDefinition(string Id, ImmutableArray<ActivityCareerDefinition> Careers);
public sealed record ActivityCrimeDefinition(string Id, double DurationSeconds, decimal Reward, double Difficulty, ImmutableDictionary<string, double> Experience, ImmutableDictionary<string, double> SuccessWeights);

public enum ActivityArea { Study, Training, Work, Crime }
public enum ActivityAttentionMode { Focused, Background }
