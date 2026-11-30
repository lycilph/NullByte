using NullByte.Core.Configuration;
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

    [Fact]
    public void AnalyzerComparesEveryNullByteCompanyCareer()
    {
        var analyzer = new WorkComparisonAnalyzer(new BalanceConfig(), ActivityCatalogFactory.CreateDefault());

        Assert.Equal(15, analyzer.Compare("software").Count);
        Assert.Equal(12, analyzer.Compare("security").Count);
    }

    [Fact]
    public void ReportIncludesSalaryXpAndSkillDependentReputation()
    {
        var report = WorkComparisonReport.Generate();

        Assert.Contains("NB $/s", report);
        Assert.Contains("BB $/s", report);
        Assert.Contains("NB XP/s", report);
        Assert.Contains("BB XP/s", report);
        Assert.Contains("BB req", report);
        Assert.Contains("BB max", report);
        Assert.Contains("pixelworks", report);
        Assert.Contains("meridian-dynamics", report);
    }
}
