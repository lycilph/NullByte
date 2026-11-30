using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class CrimeComparisonAnalyzerTests
{
    [Fact]
    public void ReferenceContainsAllTwelveBitburnerCrimes()
    {
        Assert.Equal(12, BitburnerCrimeReference.Crimes.Count);
        Assert.Contains(BitburnerCrimeReference.Crimes, crime => crime.Name == "heist");
        Assert.Contains(BitburnerCrimeReference.Crimes, crime => crime.Name == "grand-theft-auto");
    }

    [Fact]
    public void BitburnerChanceUsesWeightedSumAndMaximumSkillLevel()
    {
        var crime = BitburnerCrimeReference.Crimes.Single(crime => crime.Name == "shoplift");
        var profile = EqualProfile(1);

        var chance = CrimeComparisonAnalyzer.CalculateBitburnerSuccessChance(crime, profile);

        Assert.Equal(2.0 / 975.0 / 0.05, chance, precision: 12);
    }

    [Fact]
    public void Compare_UsesProductionNullByteFormulaAndBitburnerReferenceFormula()
    {
        var analyzer = CreateAnalyzer();

        var result = analyzer.Compare("shoplift", EqualProfile(10));

        Assert.Equal(2.0 * 10 / 975.0 / 0.05, result.NullByte.SuccessChance, precision: 10);
        Assert.Equal(result.Bitburner.SuccessChance, result.NullByte.SuccessChance, precision: 10);
        Assert.Equal(result.NullByte.SuccessChance * 300 / 2, result.NullByte.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(result.Bitburner.SuccessChance * 7_500, result.Bitburner.ExpectedMoneyPerSecond, precision: 10);
    }

    [Fact]
    public void Compare_WeightsMoneyBySuccessChanceAndExperienceBySuccessAndFailure()
    {
        var analyzer = CreateAnalyzer();
        var profile = EqualProfile(1);

        var result = analyzer.Compare("shoplift", profile);

        var bitburnerChance = 2.0 / 975.0 / 0.05;
        Assert.Equal(bitburnerChance, result.NullByte.SuccessChance, precision: 10);
        Assert.Equal(bitburnerChance * 300 / 2, result.NullByte.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(4 * (0.25 + 0.75 * bitburnerChance) / 2, result.NullByte.ExpectedExperiencePerSecond, precision: 10);

        Assert.Equal(bitburnerChance * 7_500, result.Bitburner.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(4 * (0.25 + 0.75 * bitburnerChance) / 2,
            result.Bitburner.ExpectedExperiencePerSecond, precision: 10);
    }

    [Fact]
    public void Shared_crimes_match_bitburner_success_and_experience_for_all_profiles()
    {
        var analyzer = CreateAnalyzer();
        var reportProfiles = new[]
        {
            EqualProfile(1), EqualProfile(10), EqualProfile(25), EqualProfile(50), EqualProfile(100), EqualProfile(200),
            new CrimeSkillProfile(
                "Dexterity focus",
                Enum.GetValues<SkillKind>().ToDictionary(skill => skill, skill => skill switch
                {
                    SkillKind.Dexterity => 100,
                    SkillKind.Agility => 50,
                    _ => 10
                }))
        };

        foreach (var crime in ActivityCatalogFactory.CreateDefault().Crimes)
            foreach (var profile in reportProfiles)
            {
                var result = analyzer.Compare(crime.Name, profile);
                Assert.Equal(result.Bitburner.SuccessChance, result.NullByte.SuccessChance, precision: 10);
                Assert.Equal(result.Bitburner.ExpectedExperiencePerSecond, result.NullByte.ExpectedExperiencePerSecond, precision: 10);
            }
    }

    [Fact]
    public void NullByte_money_per_success_remains_at_its_own_scale()
    {
        var result = CreateAnalyzer().Compare("shoplift", EqualProfile(10));

        Assert.Equal(300, result.NullByte.ExpectedMoneyPerSecond * 2 / result.NullByte.SuccessChance, precision: 8);
    }

    [Fact]
    public void Compare_RejectsBitburnerOnlyCrimeAsSharedCrime()
    {
        var analyzer = CreateAnalyzer();

        Assert.Throws<ArgumentException>(() => analyzer.Compare("heist", EqualProfile(100)));
    }

    [Fact]
    public void Report_IncludesEqualAndSpecializedProfilesAndMissingCrimes()
    {
        var report = CrimeComparisonReport.Generate();

        Assert.Contains("EQUAL SKILL LEVELS", report);
        Assert.Contains("SPECIALIZED SKILL PROFILES", report);
        Assert.Contains("heist", report);
        Assert.Contains("Bitburner reference data:", report);
    }

    private static CrimeComparisonAnalyzer CreateAnalyzer()
        => new(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());

    private static CrimeSkillProfile EqualProfile(int level)
        => new($"Equal L{level}", Enum.GetValues<SkillKind>().ToDictionary(skill => skill, _ => level));
}
