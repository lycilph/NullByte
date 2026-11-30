using NullByte.Core.Domain;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class ExecutionCapacityAnalyzerTests
{
    [Fact]
    public void Analyze_IncludesServersRootableAtTheHackingLevel()
    {
        var analyzer = new ExecutionCapacityAnalyzer(new ScriptRamProfiles(3.3, 6.7));
        var servers = new[]
        {
            CreateServer("home", ram: 8, requiredLevel: 1, rooted: true),
            CreateServer("n00dles", ram: 4, requiredLevel: 1),
            CreateServer("foodnstuff", ram: 8, requiredLevel: 5)
        };

        var levelOne = analyzer.Analyze(servers, hackingLevel: 1);
        var levelFive = analyzer.Analyze(servers, hackingLevel: 5);

        Assert.Equal(2, levelOne.HostCount);
        Assert.Equal(12, levelOne.TotalAvailableRam);
        Assert.Equal(3, levelOne.HackOnlyThreads);
        Assert.Equal(1, levelOne.FullCycleThreads);

        Assert.Equal(3, levelFive.HostCount);
        Assert.Equal(20, levelFive.TotalAvailableRam);
        Assert.Equal(5, levelFive.HackOnlyThreads);
        Assert.Equal(2, levelFive.FullCycleThreads);
    }

    [Fact]
    public void Analyze_AccountsForExistingAllocationsAndCloudServers()
    {
        var analyzer = new ExecutionCapacityAnalyzer(new ScriptRamProfiles(3.3, 6.7));
        var home = CreateServer("home", ram: 16, requiredLevel: 1, rooted: true);
        home.AllocateRam(3.0);

        var result = analyzer.Analyze([home], hackingLevel: 1, cloudServerCount: 1);

        Assert.Equal(2, result.HostCount);
        Assert.Equal(21, result.TotalAvailableRam);
        Assert.Equal(5, result.HackOnlyThreads);
        Assert.Equal(2, result.FullCycleThreads);
    }

    [Fact]
    public void CreateDefault_UsesTheProductionCompilerRamCosts()
    {
        var profiles = ScriptRamProfiles.CreateDefault();

        Assert.Equal(3.3, profiles.HackOnlyRamPerThread, precision: 10);
        Assert.Equal(6.7, profiles.FullCycleRamPerThread, precision: 10);
    }

    private static Server CreateServer(string hostname, double ram, int requiredLevel, bool rooted = false)
        => new(
            hostname: hostname,
            maximumMoney: 0,
            startingMoney: 0,
            baseDifficulty: 1,
            minimumSecurity: 1,
            startingSecurity: 1,
            requiredHackingLevel: requiredLevel,
            growthParameter: 0,
            maximumRam: ram,
            hasRootAccess: rooted);
}
