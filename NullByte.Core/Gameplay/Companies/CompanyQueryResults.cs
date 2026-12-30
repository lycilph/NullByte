using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Companies;

public sealed record CompanyQueryResult(
    string Id,
    string Name,
    string Description,
    double Reputation,
    bool IsEmployed,
    string CurrentCareerId,
    string CurrentRankId,
    ImmutableArray<CompanyCareerQueryResult> Careers)
{
    public ImmutableArray<CompanyRankQueryResult> Ranks =>
        Careers.SelectMany(career => career.Ranks).ToImmutableArray();
}

public sealed record CompanyCareerQueryResult(
    string Id,
    string Name,
    ImmutableArray<CompanyRankQueryResult> Ranks);

public sealed record CompanyRankQueryResult(
    string Id,
    string Name,
    string CareerId,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableDictionary<string, int> RequiredSkills,
    double RequiredCompanyReputation,
    string RequirementsText,
    bool IsCurrent,
    double FocusedSalaryPerSecond,
    double FocusedReputationPerSecond,
    ImmutableDictionary<string, double> ReputationWeights);
