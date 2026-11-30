using System.Diagnostics;
namespace NullByte.Core.Domain;

/// <summary>
/// One position on a career path. All rates are per second of work.
/// </summary>
/// <param name="Title">Display title, e.g. <c>Senior Developer</c>.</param>
/// <param name="SalaryPerSecond">Money earned each second.</param>
/// <param name="ReputationPerSecond">Company reputation earned each second at the configured reference skill level.</param>
/// <param name="RequiredReputation">Company reputation needed to hold this rank.</param>
/// <param name="RequiredLevels">Skill levels needed to hold this rank (skills not listed need none).</param>
/// <param name="ExperiencePerSecond">Experience gained each second, per skill.</param>
/// <param name="ReputationWeights">Relative contribution of each skill to company reputation; weights are normalized.</param>
[DebuggerDisplay("{Title}, Salary/sec: {SalaryPerSecond:N2}, Reputation required: {RequiredReputation:N2}")]
public sealed record JobRank(
    string Title,
    double SalaryPerSecond,
    double ReputationPerSecond,
    double RequiredReputation,
    IReadOnlyDictionary<SkillKind, int> RequiredLevels,
    IReadOnlyDictionary<SkillKind, double> ExperiencePerSecond,
    IReadOnlyDictionary<SkillKind, double> ReputationWeights)
{
    /// <summary>Minimum weighted skill level used when calculating reputation for this rank.</summary>
    public double ReputationSkillFloor { get; init; }
}