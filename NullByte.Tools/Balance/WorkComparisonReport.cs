using System.Text;
using NullByte.Core.Configuration;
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
        output.AppendLine("Bitburner salary and XP are converted from its 200 ms work cycle to per-second rates.");
        output.AppendLine("Bitburner reputation is shown at minimum rank requirements and at maximum skills.");
        output.AppendLine("NullByte reputation is fixed; Bitburner reputation depends on job performance.");
        output.AppendLine();

        foreach (var career in new[] { "software", "security" })
        {
            output.AppendLine(career.ToUpperInvariant());
            output.AppendLine(new string('-', career.Length));
            output.AppendLine(string.Format(
                "{0,-20} {1,-22} {2,9} {3,9} {4,9} {5,9} {6,10} {7,10} {8,10}",
                "Company", "Rank", "NB $/s", "BB $/s", "NB XP/s", "BB XP/s", "NB rep/s", "BB req", "BB max"));
            foreach (var row in analyzer.Compare(career))
                output.AppendLine(FormattableString.Invariant($"{row.Company,-20} {row.Title,-22} {row.NullByteSalaryPerSecond,9:0.##} {row.BitburnerSalaryPerSecond,9:0.##} {row.NullByteExperiencePerSecond,9:0.##} {row.BitburnerExperiencePerSecond,9:0.##} {row.NullByteReputationPerSecond,10:0.###} {row.BitburnerReputationAtRequirementsPerSecond,10:0.###} {row.BitburnerReputationAtMaxSkillsPerSecond,10:0.###}"));
            output.AppendLine();
        }

        output.AppendLine("Interpretation:");
        output.AppendLine("- Money is an absolute comparison only after considering each game's overall economy scale.");
        output.AppendLine("- XP is total XP across the skills awarded by the job.");
        output.AppendLine("- Bitburner reputation is skill-dependent; 'BB req' evaluates the job at its stated minimum requirements.");
        output.AppendLine("- Background work is a NullByte mechanic; Bitburner's company-work model has no direct equivalent here.");
        return output.ToString();
    }
}