using System.Text;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

/// <summary>Formats the NullByte versus Bitburner crime comparison.</summary>
public static class CrimeComparisonReport
{
    private static readonly int[] EqualSkillLevels = [1, 10, 25, 50, 100, 200];

    public static string Generate()
    {
        var catalog = ActivityCatalogFactory.CreateDefault();
        var analyzer = new CrimeComparisonAnalyzer(new BalanceConfig(), catalog);
        var output = new StringBuilder();

        output.AppendLine("Crime comparison: NullByte vs Bitburner");
        output.AppendLine("========================================");
        output.AppendLine("Bitburner reference snapshot: bitburner-official/bitburner-src dev, 2026-11-30.");
        output.AppendLine("Baseline: focused activity; no intelligence, augmentations, BitNode, or player multipliers.");
        output.AppendLine("Income and XP are expected values per second, including failed attempts.");
        output.AppendLine("A failed crime pays no money and awards 25% of its normal XP in both models.");
        output.AppendLine();

        WriteEqualSkillComparison(output, analyzer, catalog);
        WriteSpecializedProfiles(output, analyzer, catalog);
        WriteBitburnerOnlyCrimes(output, catalog);

        output.AppendLine("Reference formula: sum(skill level × crime success weight) / 975 / difficulty, capped at 100%.");
        output.AppendLine("Shared crime success chances and XP are aligned to the Bitburner baseline.");
        output.AppendLine("Bitburner reference data: " + BitburnerCrimeReference.SourceUrl);
        output.AppendLine("Bitburner success formula: " + BitburnerCrimeReference.FormulaSourceUrl);
        output.AppendLine("NullByte money payouts remain at the existing 1/50 Bitburner scale; expected money/s therefore differs with payout and success chance.");

        return output.ToString();
    }

    private static void WriteEqualSkillComparison(
        StringBuilder output,
        CrimeComparisonAnalyzer analyzer,
        ActivityCatalog catalog)
    {
        output.AppendLine("SHARED CRIMES — EQUAL SKILL LEVELS");
        output.AppendLine("---------------------------------");
        output.AppendLine($"{"Crime",-20} {"Level",5} {"Chance NB/BB",19} {"Money/s NB/BB",25} {"XP/s NB/BB",22}");

        foreach (var crime in catalog.Crimes)
        {
            foreach (var level in EqualSkillLevels)
            {
                var result = analyzer.Compare(crime.Name, EqualProfile(level));
                output.AppendLine(
                    $"{crime.Name,-20} {level,5} " +
                    $"{FormatPair(result.NullByte.SuccessChance, result.Bitburner.SuccessChance, "P1"),19} " +
                    $"{FormatPair(result.NullByte.ExpectedMoneyPerSecond, result.Bitburner.ExpectedMoneyPerSecond, "N1"),25} " +
                    $"{FormatPair(result.NullByte.ExpectedExperiencePerSecond, result.Bitburner.ExpectedExperiencePerSecond, "N2"),22}");
            }
        }

        output.AppendLine();
    }

    private static void WriteSpecializedProfiles(
        StringBuilder output,
        CrimeComparisonAnalyzer analyzer,
        ActivityCatalog catalog)
    {
        output.AppendLine("SHARED CRIMES — SPECIALIZED SKILL PROFILES");
        output.AppendLine("------------------------------------------");
        output.AppendLine("Profiles use explicit levels to expose the effect of crime-specific success weights.");
        output.AppendLine($"{"Profile",-19} {"Crime",-20} {"Chance NB/BB",19} {"Money/s NB/BB",25} {"XP/s NB/BB",22}");

        foreach (var profile in CreateSpecializedProfiles())
        {
            foreach (var crime in catalog.Crimes)
            {
                var result = analyzer.Compare(crime.Name, profile);
                output.AppendLine(
                    $"{profile.Name,-19} {crime.Name,-20} " +
                    $"{FormatPair(result.NullByte.SuccessChance, result.Bitburner.SuccessChance, "P1"),19} " +
                    $"{FormatPair(result.NullByte.ExpectedMoneyPerSecond, result.Bitburner.ExpectedMoneyPerSecond, "N1"),25} " +
                    $"{FormatPair(result.NullByte.ExpectedExperiencePerSecond, result.Bitburner.ExpectedExperiencePerSecond, "N2"),22}");
            }
        }

        output.AppendLine();
    }

    private static void WriteBitburnerOnlyCrimes(StringBuilder output, ActivityCatalog catalog)
    {
        var nullByteNames = catalog.Crimes.Select(crime => crime.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        output.AppendLine("BITBURNER CRIMES NOT YET IN NULLBYTE");
        output.AppendLine("-----------------------------------");
        output.AppendLine($"{"Crime",-20} {"Duration",10} {"Payout",14} {"Difficulty",12} {"Base payout/s",15}");

        foreach (var crime in BitburnerCrimeReference.Crimes.Where(crime => !nullByteNames.Contains(crime.Name)))
        {
            output.AppendLine(
                $"{crime.Name,-20} {crime.DurationSeconds,9:0.#}s {crime.Money,14:N0} " +
                $"{crime.Difficulty,12:0.###} {crime.Money / crime.DurationSeconds,15:N1}");
        }

        output.AppendLine();
    }

    private static CrimeSkillProfile EqualProfile(int level)
        => new($"Equal L{level}", Enum.GetValues<SkillKind>().ToDictionary(skill => skill, _ => level));

    private static IReadOnlyList<CrimeSkillProfile> CreateSpecializedProfiles() =>
    [
        Profile("Dexterity focus", (SkillKind.Dexterity, 100), (SkillKind.Agility, 50)),
        Profile("Hacking focus", (SkillKind.Hacking, 100), (SkillKind.Dexterity, 25), (SkillKind.Agility, 25)),
        Profile("Physical focus", (SkillKind.Strength, 75), (SkillKind.Defense, 75), (SkillKind.Dexterity, 75), (SkillKind.Agility, 75)),
        Profile("Charisma focus", (SkillKind.Charisma, 100), (SkillKind.Dexterity, 50), (SkillKind.Agility, 25))
    ];

    private static CrimeSkillProfile Profile(
        string name,
        params (SkillKind Skill, int Level)[] specialized)
    {
        var levels = Enum.GetValues<SkillKind>().ToDictionary(skill => skill, _ => 10);
        foreach (var (skill, level) in specialized)
            levels[skill] = level;
        return new CrimeSkillProfile(name, levels);
    }

    private static string FormatPair(double nullByte, double bitburner, string format)
        => $"{nullByte.ToString(format),10} / {bitburner.ToString(format),10}";
}
