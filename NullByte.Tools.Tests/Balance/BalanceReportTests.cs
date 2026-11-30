using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class BalanceReportTests
{
    [Fact]
    public void Generate_UsesDefaultContentAndIncludesAllBalanceSections()
    {
        var report = BalanceReport.Generate();
        Assert.Contains("SKILL PROGRESSION", report);
        Assert.Contains("COURSES AND FACILITIES", report);
        Assert.Contains("CRIMES", report);
        Assert.Contains("CAREERS", report);
        Assert.Contains("BOTNET INVESTMENTS", report);
        Assert.Contains("CLOUD SERVERS", report);
    }

    [Fact]
    public void Generate_ReportsSkillMilestonesAndActivityTimeEstimates()
    {
        var report = BalanceReport.Generate();
        Assert.Contains("Algorithms", report);
        Assert.Contains("Computer sci.", report);
        Assert.Contains("1,000", report);
        Assert.Contains("days", report);
    }

    [Fact]
    public void Generate_ReportsExpectedCrimeIncomeAtRepresentativeLevels()
    {
        var report = BalanceReport.Generate();
        Assert.Contains("shoplift", report);
        Assert.Contains("L1", report);
        Assert.Contains("L25", report);
        Assert.Contains("L50", report);
        Assert.Contains("L100", report);
        Assert.Contains("focused / background", report);
    }

    [Fact]
    public void Generate_ReportsInitialNetworkHackingYieldWithExplicitAssumptions()
    {
        var report = BalanceReport.Generate();
        Assert.Contains("HACKING ECONOMY — SUSTAINABLE CYCLES", report);
        Assert.Contains("n00dles", report);
        Assert.Contains("foodnstuff", report);
        Assert.Contains("2x the server requirement", report);
        Assert.Contains("Expected income from sequential hack -> grow -> weaken cycles", report);
        Assert.Contains("minimum grow threads needed to restore", report);
        Assert.Contains("Expected/s", report);
    }

    [Fact]
    public void Generate_ReportsScriptExecutionCapacity()
    {
        var report = BalanceReport.Generate();

        Assert.Contains("SCRIPT EXECUTION CAPACITY", report);
        Assert.Contains("hack-only 3.3 GB", report);
        Assert.Contains("full cycle 6.7 GB", report);
        Assert.Contains("Potential rooted network capacity by hacking level", report);
        Assert.Contains("Additional capacity from rooted 8 GB cloud servers", report);
        Assert.Contains("production compiler", report);
    }

    [Fact]
    public void Generate_ReportsInvestmentPaybackAndCloudServerCosts()
    {
        var report = BalanceReport.Generate();
        Assert.Contains("First node", report);
        Assert.Contains("RAM 1 -> 2", report);
        Assert.Contains("Core 1 -> 2", report);
        Assert.Contains("Server 1:", report);
        Assert.Contains("8 GB -> 16 GB", report);
        Assert.Contains("no artificial payback", report);
    }
}
