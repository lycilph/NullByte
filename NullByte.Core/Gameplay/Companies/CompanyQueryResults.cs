using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Companies;

public sealed record CompanyQueryResult(
    string Id,
    string Name,
    string Description,
    double Reputation,
    bool IsEmployed,
    string CurrentRankId,
    ImmutableArray<CompanyRankQueryResult> Ranks);

public sealed record CompanyRankQueryResult(
    string Id,
    string Name,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableDictionary<string, int> RequiredSkills,
    double RequiredCompanyReputation,
    string RequirementsText,
    bool IsCurrent);
