using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

public sealed record NullByteWorkRankOutcome(
    string Company,
    int RankNumber,
    string Title,
    double SalaryPerSecond,
    double ExperiencePerSecond,
    double ReputationAtRequirementsPerSecond,
    double ReputationAtMaximumCoreSkillsPerSecond,
    double RequiredReputation,
    IReadOnlyDictionary<SkillKind, int> RequiredLevels);

public sealed record BitburnerWorkRankOutcome(
    int RankNumber,
    BitburnerWorkRank Rank,
    double ExperiencePerSecond,
    double ReputationAtRequirementsPerSecond,
    double ReputationAtMaximumCoreSkillsPerSecond);

public sealed class WorkComparisonAnalyzer
{
    private readonly ActivityFormulas activityFormulas;
    private readonly ActivityCatalog catalog;
    private readonly BalanceConfig balance;

    public WorkComparisonAnalyzer(BalanceConfig balance, ActivityCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(balance);
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.balance = balance;
        activityFormulas = new ActivityFormulas(balance);
    }

    public IReadOnlyList<NullByteWorkRankOutcome> GetNullByteRanks(string career)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(career);

        var results = new List<NullByteWorkRankOutcome>();
        foreach (var company in catalog.Companies)
        {
            foreach (var nullByteCareer in company.Careers.Where(item =>
                         item.Name.Equals(career, StringComparison.OrdinalIgnoreCase)))
            {
                for (var i = 0; i < nullByteCareer.Ranks.Count; i++)
                {
                    var rank = nullByteCareer.Ranks[i];
                    var requiredSkills = CreateSkills(rank.RequiredLevels);
                    var maximumSkills = CreateSkills(Enum.GetValues<SkillKind>().ToDictionary(
                        skill => skill, _ => BitburnerWorkReference.MaximumSkillLevel));
                    var ratesAtRequirements = activityFormulas.CalculateJobRates(rank, requiredSkills, ActivityMode.Focused);
                    var ratesAtMaximum = activityFormulas.CalculateJobRates(rank, maximumSkills, ActivityMode.Focused);
                    results.Add(new NullByteWorkRankOutcome(
                        company.Name,
                        i + 1,
                        rank.Title,
                        ratesAtRequirements.MoneyPerSecond,
                        ratesAtRequirements.ExperiencePerSecond.Values.Sum(),
                        ratesAtRequirements.ReputationPerSecond,
                        ratesAtMaximum.ReputationPerSecond,
                        rank.RequiredReputation,
                        rank.RequiredLevels));
                }
            }
        }

        return results;
    }

    private PlayerSkills CreateSkills(IReadOnlyDictionary<SkillKind, int> levels)
    {
        var skills = new PlayerSkills();
        var formulas = new SkillFormulas(balance);
        foreach (var skill in Enum.GetValues<SkillKind>())
        {
            var level = levels.GetValueOrDefault(skill, 1);
            skills.AddExperience(skill, formulas.CalculateExperienceForLevel(skill, level));
        }
        return skills;
    }

    public IReadOnlyList<BitburnerWorkRankOutcome> GetBitburnerRanks(string career)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(career);

        return BitburnerWorkReference.Ranks
            .Where(rank => rank.Career.Equals(career, StringComparison.OrdinalIgnoreCase))
            .Select((rank, index) => new BitburnerWorkRankOutcome(
                index + 1,
                rank,
                rank.ExperiencePerSecond.Values.Sum(),
                CalculateReputationPerSecond(rank, rank.RequiredLevels),
                CalculateReputationPerSecond(
                    rank,
                    Enum.GetValues<SkillKind>().ToDictionary(
                        skill => skill,
                        _ => BitburnerWorkReference.MaximumSkillLevel))))
            .ToArray();
    }

    private static double CalculateReputationPerSecond(
        BitburnerWorkRank rank,
        IReadOnlyDictionary<SkillKind, int> skills,
        int intelligenceLevel = 0)
    {
        // Bitburner calculates company reputation per 200 ms cycle, then the
        // game advances five cycles per second. NullByte has no Intelligence skill,
        // so the comparison keeps that separate contribution at its baseline of zero.
        var weightedSkill = rank.Effectiveness.Sum(entry =>
            entry.Value * skills.GetValueOrDefault(entry.Key) / BitburnerWorkReference.MaximumSkillLevel);
        var reputationPerCycle =
            rank.ReputationMultiplier * weightedSkill / 100.0
            + (double)intelligenceLevel / BitburnerWorkReference.MaximumSkillLevel;

        return reputationPerCycle * 5.0;
    }
}
