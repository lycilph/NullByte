using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Formulas;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class HackingCycleAnalyzerTests
{
    [Fact]
    public void Analyze_AccountsForFailedHackAttemptsInExpectedIncomeAndDuration()
    {
        var formulas = new FormulaSet(new BalanceConfig());
        var analyzer = new HackingCycleAnalyzer(formulas);
        var server = CreateServer();

        var result = analyzer.Analyze(server, hackingLevel: 20, hackThreads: 2);

        var playerExperience = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, 20);
        var player = new Player(ServerId.New(), startingHackingExperience: playerExperience);
        var cycleStart = CreateServer(money: server.MaximumMoney, security: server.MinimumSecurity);
        var expectedChance = formulas.ServerOperations.CalculateHackChance(player, cycleStart);
        var expectedHackAmount = formulas.ServerOperations.CalculateHackAmount(player, cycleStart, 2);
        var expectedHackDuration = formulas.ServerOperations.CalculateHackDuration(player, cycleStart);

        Assert.Equal(expectedChance, result.HackChance, precision: 10);
        Assert.Equal(expectedHackAmount, result.MoneyPerSuccessfulHack, precision: 10);
        Assert.Equal(expectedHackDuration.TotalSeconds, result.HackDurationSeconds, precision: 10);
        Assert.Equal(result.HackChance * result.MoneyPerSuccessfulHack, result.ExpectedMoneyPerAttempt, precision: 10);
        Assert.Equal(
            result.HackDurationSeconds + result.HackChance * (result.GrowDurationSeconds + result.WeakenDurationSeconds),
            result.ExpectedDurationPerAttemptSeconds,
            precision: 10);
        Assert.Equal(
            result.ExpectedMoneyPerAttempt / result.ExpectedDurationPerAttemptSeconds,
            result.ExpectedMoneyPerSecond,
            precision: 10);
    }

    [Fact]
    public void Analyze_CalculatesMinimumGrowAndWeakenThreadsForARepeatableCycle()
    {
        var formulas = new FormulaSet(new BalanceConfig());
        var analyzer = new HackingCycleAnalyzer(formulas);
        var server = CreateServer();
        const int hackingLevel = 20;
        const int hackThreads = 2;

        var result = analyzer.Analyze(server, hackingLevel, hackThreads);

        var playerExperience = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, hackingLevel);
        var player = new Player(ServerId.New(), startingHackingExperience: playerExperience);
        var cycleStart = CreateServer(money: server.MaximumMoney, security: server.MinimumSecurity);
        var stolen = formulas.ServerOperations.CalculateHackAmount(player, cycleStart, hackThreads);
        var securityAfterHack = server.MinimumSecurity + formulas.ServerOperations.CalculateHackSecurityIncrease(hackThreads);
        var afterHack = CreateServer(money: server.MaximumMoney - stolen, security: securityAfterHack);

        Assert.True(result.CanRestoreServer);
        Assert.True(formulas.ServerOperations.CalculateGrowthAmount(afterHack, result.GrowThreads) >= stolen);
        if (result.GrowThreads > 1)
            Assert.True(formulas.ServerOperations.CalculateGrowthAmount(afterHack, result.GrowThreads - 1) < stolen);

        var securityAfterGrow =
            securityAfterHack + formulas.ServerOperations.CalculateGrowSecurityIncrease(result.GrowThreads);
        var totalSecurityIncrease = securityAfterGrow - server.MinimumSecurity;
        var expectedWeakenThreads = (int)Math.Ceiling(
            totalSecurityIncrease / formulas.ServerOperations.CalculateWeakenSecurityDecrease());

        Assert.Equal(expectedWeakenThreads, result.WeakenThreads);
        Assert.True(formulas.ServerOperations.CalculateWeakenSecurityDecrease(result.WeakenThreads) >= totalSecurityIncrease);
    }

    private static Server CreateServer(double? money = null, double? security = null)
        => new(
            hostname: "target",
            maximumMoney: 100_000,
            startingMoney: money ?? 100_000,
            baseDifficulty: 10,
            minimumSecurity: 1,
            startingSecurity: security ?? 1,
            requiredHackingLevel: 10,
            growthParameter: 20,
            maximumRam: 8,
            hasRootAccess: true);
}
