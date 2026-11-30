using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class WorkComparisonReportTests
{
    [Fact]
    public void ReferenceContainsCurrentSoftwareAndSecurityRanks()
    {
        Assert.Equal(12, BitburnerWorkReference.Ranks.Count);
        Assert.Equal(8, BitburnerWorkReference.Ranks.Count(rank => rank.Career == "software"));
        Assert.Equal(4, BitburnerWorkReference.Ranks.Count(rank => rank.Career == "security"));
    }

    [Theory]
    [InlineData("software")]
    [InlineData("security")]
    public void AnalyzerReturnsEveryRankFromBothCareerLadders(string career)
    {
        var analyzer = new WorkComparisonAnalyzer(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());

        Assert.Equal(15, analyzer.GetNullByteRanks(career).Count);
        Assert.Equal(career == "software" ? 8 : 4, analyzer.GetBitburnerRanks(career).Count);
    }

    [Fact]
    public void BitburnerReferenceConvertsAllSoftwareExperienceToPerSecond()
    {
        var analyzer = new WorkComparisonAnalyzer(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());
        var ranks = analyzer.GetBitburnerRanks("software");

        Assert.Equal(.35, ranks[0].ExperiencePerSecond, 6);
        Assert.Equal(12.5, ranks[7].ExperiencePerSecond, 6);
    }

    [Fact]
    public void BitburnerReputationUsesJobPerformanceAndPerSecondConversion()
    {
        var analyzer = new WorkComparisonAnalyzer(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());
        var firstRank = analyzer.GetBitburnerRanks("software")[0];

        Assert.Equal(0.0039230769, firstRank.ReputationAtRequirementsPerSecond, 8);
        Assert.Equal(4.5, firstRank.ReputationAtMaximumCoreSkillsPerSecond, 6);
    }

    [Fact]
    public void ReportIncludesCompleteIndependentLaddersAndComparisonAssumptions()
    {
        var report = WorkComparisonReport.Generate();

        Assert.Contains("NULLBYTE", report);
        Assert.Contains("BITBURNER REFERENCE", report);
        Assert.Contains("Salary/s", report);
        Assert.Contains("XP/s", report);
        Assert.Contains("Rep @ req/s", report);
        Assert.Contains("Rep @ max/s", report);
        Assert.Contains("Rep @ max/s", report);
        Assert.Contains("Chief Technology Officer (final)", report);
        Assert.Contains("pixelworks", report);
        Assert.Contains("meridian-dynamics", report);
        Assert.Contains("normalized to skill level 975", report);
    }
}
