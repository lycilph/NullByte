using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class BalanceReportTests
{
    [Fact]
    public void Generate_UsesDefaultContentAndIncludesAllBalanceSections()
    {
        var report = BalanceReport.Generate();

        Assert.Contains("COURSES", report);
        Assert.Contains("CRIMES", report);
        Assert.Contains("CAREERS", report);
        Assert.Contains("shoplift", report);
        Assert.Contains("algorithms", report);
    }

    [Fact]
    public void Generate_UsesProductionBalanceDefaults()
    {
        var report = BalanceReport.Generate();

        Assert.Contains("L1", report);
        Assert.Contains("L25", report);
        Assert.Contains("L50", report);
        Assert.Contains("L100", report);
    }
}
