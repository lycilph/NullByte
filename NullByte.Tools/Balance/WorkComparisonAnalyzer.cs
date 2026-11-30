using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

public sealed record WorkComparisonOutcome(
    string Career,
    string Title,
    double NullByteSalaryPerSecond,
    double BitburnerSalaryPerSecond,
    double NullByteExperiencePerSecond,
    double BitburnerExperiencePerSecond,
    double NullByteReputationPerSecond,
    double BitburnerReputationAtRequirementsPerSecond,
    double BitburnerReputationAtMaxSkillsPerSecond);

public sealed class WorkComparisonAnalyzer
{
    private readonly ActivityFormulas activityFormulas;
    private readonly ActivityCatalog catalog;

    public WorkComparisonAnalyzer(BalanceConfig balance, ActivityCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(balance);
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        activityFormulas = new ActivityFormulas(balance);
    }

    public IReadOnlyList<WorkComparisonOutcome> Compare(string career)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(career);

        var nullByteRanks = catalog.Companies
            .SelectMany(company => company.Careers.Where(item => item.Name.Equals(career, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(item => item.Ranks)
            .ToArray();
        var bitburnerRanks = BitburnerWorkReference.Ranks
            .Where(item => item.Career.Equals(career, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var count = Math.Min(nullByteRanks.Length, bitburnerRanks.Length);
        var results = new List<WorkComparisonOutcome>(count);
        for (var i = 0; i < count; i++)
        {
            var nb = nullByteRanks[i];
            var bb = bitburnerRanks[i];
            var nbRates = activityFormulas.CalculateJobRates(nb, ActivityMode.Focused);
            var bbXp = bb.ExperiencePerSecond.Values.Sum();
            results.Add(new WorkComparisonOutcome(
                career,
                nb.Title,
                nbRates.MoneyPerSecond,
                bb.BaseSalaryPerSecond,
                nbRates.ExperiencePerSecond.Values.Sum(),
                bbXp,
                nbRates.ReputationPerSecond,
                CalculateReputation(bb, bb.RequiredLevels),
                CalculateReputation(bb, Enum.GetValues<SkillKind>().ToDictionary(skill => skill, _ => BitburnerWorkReference.MaximumSkillLevel))));
        }
        return results;
    }

    private static double CalculateReputation(BitburnerWorkRank rank, IReadOnlyDictionary<SkillKind, int> skills)
    {
        var performance = rank.Effectiveness.Sum(entry =>
            entry.Value * skills.GetValueOrDefault(entry.Key, 1) / BitburnerWorkReference.MaximumSkillLevel);
        return rank.ReputationMultiplier * performance / 100.0;
    }
}