using System.Text;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

public static class BalanceReport
{
    public static string Generate()
    {
        var balance = new BalanceConfig();
        var formulas = new FormulaSet(balance);
        var catalog = ActivityCatalogFactory.CreateDefault();

        var output = new StringBuilder();

        output.AppendLine("NullByte balance report");
        output.AppendLine("=======================");
        output.AppendLine();
        output.AppendLine("${nameof(BalanceConfig)} (production defaults)");
        output.AppendLine();

        WriteActivitySummary(output, catalog, formulas);
        WriteCrimeSummary(output, catalog, formulas);
        WriteCareerSummary(output, catalog, formulas);

        return output.ToString();
    }

    private static void WriteActivitySummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("COURSES");
        output.AppendLine("-------");

        foreach (var facility in catalog.Facilities)
        {
            output.AppendLine("$[{facility.Name}] {facility.Kind} ({facility.ExperienceMultiplier:0.##}x XP, {facility.CostMultiplier:0.##}x cost)");

            foreach (var course in catalog.Courses.Where(c => c.Kind == facility.Kind))
            {
                var rates = formulas.Activities.CalculateClassRates(course, facility, ActivityMode.Focused);
                var experience = string.Join(", ", rates.ExperiencePerSecond.Select(x => "${x.Key.ToString().ToLowerInvariant()} {x.Value:0.##}/s"));
                output.AppendLine("$  {course.Name,-18} {rates.MoneyPerSecond,8:0.##}/s   {experience}");
            }
        }

        output.AppendLine();
    }

    private static void WriteCrimeSummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("CRIMES");
        output.AppendLine("------");
        output.AppendLine("Expected money/s at equal skill levels (focused):");

        foreach (var crime in catalog.Crimes)
        {
            var rows = new List<string>();

            foreach (var level in new[] { 1, 25, 50, 100 })
            {
                var skills = CreateEqualSkills(formulas.Skills, level);
                var chance = formulas.Activities.CalculateCrimeSuccessChance(crime, skills);
                var expected = chance * crime.Money / crime.DurationSeconds;
                rows.Add("${L{level} {chance:P0} $${expected:0.##}/s}");
            }

            output.AppendLine("$  {crime.Name,-18} {string.Join(" | ", rows)}");
        }

        output.AppendLine();
    }

    private static void WriteCareerSummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("CAREERS");
        output.AppendLine("-------");

        foreach (var company in catalog.Companies)
        {
            foreach (var career in company.Careers)
            {
                output.AppendLine("$[{company.Name}] {career.Name}");

                foreach (var rank in career.Ranks)
                {
                    var rates = formulas.Activities.CalculateJobRates(rank, ActivityMode.Focused);
                    output.AppendLine("$  {rank.Title,-22} $${rates.MoneyPerSecond:0.##}/s   {rates.ReputationPerSecond:0.##} rep/s");
                }
            }
        }
    }

    private static PlayerSkills CreateEqualSkills(SkillFormulas formulas, int level)
    {
        var skills = new PlayerSkills();
        var experience = formulas.CalculateExperienceForLevel(SkillKind.Hacking, level);

        foreach (var kind in Enum.GetValues<SkillKind>())
            skills.AddExperience(kind, experience);

        return skills;
    }
}
