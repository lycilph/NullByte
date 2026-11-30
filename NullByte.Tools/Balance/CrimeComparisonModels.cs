using NullByte.Core.Domain;

namespace NullByte.Tools.Balance;

/// <summary>Skill levels used for a reproducible crime comparison.</summary>
public sealed record CrimeSkillProfile(
    string Name,
    IReadOnlyDictionary<SkillKind, int> Levels)
{
    public int GetLevel(SkillKind skill) => Levels.GetValueOrDefault(skill, 1);
}

public sealed record CrimeBalanceOutcome(
    double SuccessChance,
    double ExpectedMoneyPerSecond,
    double ExpectedExperiencePerSecond);

public sealed record CrimeComparisonResult(
    string CrimeName,
    CrimeSkillProfile Profile,
    CrimeBalanceOutcome NullByte,
    CrimeBalanceOutcome Bitburner);
