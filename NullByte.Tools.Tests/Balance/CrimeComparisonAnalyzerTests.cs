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

        Assert.Equal(1.0, result.NullByte.SuccessChance, precision: 10);
        Assert.Equal(2.0 * 10 / 975.0 / 0.05, result.Bitburner.SuccessChance, precision: 10);
        Assert.Equal(150, result.NullByte.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(result.Bitburner.SuccessChance * 7_500, result.Bitburner.ExpectedMoneyPerSecond, precision: 10);
    }

    [Fact]
    public void Compare_WeightsMoneyBySuccessChanceAndExperienceBySuccessAndFailure()
    {
        var analyzer = CreateAnalyzer();
        var profile = EqualProfile(1);

        var result = analyzer.Compare("shoplift", profile);

        Assert.Equal(0.2, result.NullByte.SuccessChance, precision: 10);
        Assert.Equal(0.2 * 150, result.NullByte.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(4 * (0.25 + 0.75 * 0.2) / 2, result.NullByte.ExpectedExperiencePerSecond, precision: 10);

        var bitburnerChance = 2.0 / 975.0 / 0.05;
        Assert.Equal(bitburnerChance * 7_500, result.Bitburner.ExpectedMoneyPerSecond, precision: 10);
        Assert.Equal(4 * (0.25 + 0.75 * bitburnerChance) / 2,
            result.Bitburner.ExpectedExperiencePerSecond, precision: 10);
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
