using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record CompanyView(
    string Id,
    string Name,
    string Description,
    double Reputation,
    bool IsEmployed,
    string CurrentRankId,
    ImmutableArray<CompanyRankView> Ranks);

public sealed record CompanyRankView(
    string Id,
    string Name,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableDictionary<string, int> RequiredSkills,
    double RequiredCompanyReputation,
    string RequirementsText,
    bool IsCurrent);
