using System.Text;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

public static class WorkComparisonReport
{
    public static string Generate()
    {
        var analyzer = new WorkComparisonAnalyzer(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());
        var output = new StringBuilder();

        output.AppendLine("NullByte vs Bitburner work comparison");
        output.AppendLine("=====================================");
        output.AppendLine("Rates are per second. Bitburner salary and XP are converted from its 200 ms work cycle.");
        output.AppendLine("The ladders are listed independently; ranks are not paired by ordinal position.");
        output.AppendLine("Bitburner reputation uses its job-performance formula at required skills and maximum core skills.");
        output.AppendLine("The Intelligence contribution is excluded because NullByte has no equivalent skill.");
        output.AppendLine("Bitburner salary assumes a company salary multiplier of 1 and no player multipliers.");
        output.AppendLine();

        foreach (var career in new[] { "software", "security" })
        {
            output.AppendLine(career.ToUpperInvariant());
            output.AppendLine(new string('-', career.Length));
            output.AppendLine("NULLBYTE");
            output.AppendLine(string.Format(
                "{0,-20} {1,4} {2,-22} {3,9} {4,9} {5,10} {6,12} {7}",
                "Company", "Rank", "Title", "Salary/s", "XP/s", "Rep/s", "Req. rep", "Required skills"));

            foreach (var row in analyzer.GetNullByteRanks(career))
                output.AppendLine(FormattableString.Invariant(
                    $"{row.Company,-20} {row.RankNumber,4} {row.Title,-22} {row.SalaryPerSecond,9:0.##} {row.ExperiencePerSecond,9:0.##} {row.ReputationPerSecond,10:0.###} {row.RequiredReputation,12:0} {FormatLevels(row.RequiredLevels)}"));

            output.AppendLine();
            output.AppendLine("BITBURNER REFERENCE");
            output.AppendLine(string.Format(
                "{0,4} {1,-32} {2,10} {3,9} {4,12} {5,12} {6,12} {7}",
                "Rank", "Title", "Salary/s", "XP/s", "Rep @ req/s", "Rep @ max/s", "Req. rep", "Required skills"));

            foreach (var row in analyzer.GetBitburnerRanks(career))
                output.AppendLine(FormattableString.Invariant(
                    $"{row.RankNumber,4} {row.Rank.Title,-32} {row.Rank.BaseSalaryPerSecond,10:0.##} {row.ExperiencePerSecond,9:0.##} {row.ReputationAtRequirementsPerSecond,12:0.####} {row.ReputationAtMaximumCoreSkillsPerSecond,12:0.####} {row.Rank.RequiredReputation,12:0} {FormatLevels(row.Rank.RequiredLevels)}"));

            output.AppendLine();
        }

        output.AppendLine("Interpretation:");
        output.AppendLine("- Compare the full ladders, not matching row numbers: the games have different rank counts and titles.");
        output.AppendLine("- Salary is not a direct balance target; company multipliers and each game's economy scale differ.");
        output.AppendLine("- XP/s is the sum across all skills awarded by the job.");
        output.AppendLine("- Bitburner reputation is skill-dependent; the maximum column assumes all core skills are at level 975.");
        output.AppendLine("- NullByte reputation is fixed once a rank is reached.");
        output.AppendLine("- Background work is a NullByte mechanic; Bitburner's company-work model also has an 80% background-work penalty.");
        return output.ToString();
    }

    private static string FormatLevels(IReadOnlyDictionary<SkillKind, int> levels)
    {
        if (levels.Count == 0)
            return "none";

        return string.Join(", ", levels
            .OrderBy(entry => entry.Key)
            .Select(entry => $"{entry.Key.ToString().ToLowerInvariant()}:{entry.Value}"));
    }
}
