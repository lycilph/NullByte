using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CompanyRankDefinition(
    string Id,
    string Name,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ProgressionRequirements Requirements);
