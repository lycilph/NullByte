using NullByte.Core.Configuration;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class HackingProgressionSimulatorTests
{
    [Fact]
    public void Run_HackOnly_AccumulatesExpectedMoneyAndExperience()
    {
        var simulator = new HackingProgressionSimulator(new BalanceConfig());
        var scenario = CreateScenario(HackingProgressionStrategy.HackOnly);

        var result = simulator.Run(scenario);

        Assert.True(result.FinalSnapshot.PlayerMoney > scenario.InitialMoney);
        Assert.True(result.FinalSnapshot.HackingExperience > scenario.InitialHackingExperience);
        Assert.True(result.FinalSnapshot.TargetMoney < scenario.Target.StartingMoney);
        Assert.Equal(0, result.FinalSnapshot.CompletedGrows);
        Assert.Equal(0, result.FinalSnapshot.CompletedWeakens);
    }

    [Fact]
    public void Run_HackGrowWeaken_RestoresTargetAndCompletesAllOperations()
    {
        var simulator = new HackingProgressionSimulator(new BalanceConfig());
        var result = simulator.Run(CreateScenario(HackingProgressionStrategy.HackGrowWeaken));

        Assert.True(result.FinalSnapshot.CompletedHacks > 0);
        Assert.Equal(result.FinalSnapshot.CompletedHacks, result.FinalSnapshot.CompletedGrows);
        Assert.Equal(result.FinalSnapshot.CompletedHacks, result.FinalSnapshot.CompletedWeakens);
        Assert.True(result.FinalSnapshot.TargetMoney > 0);
        Assert.True(result.FinalSnapshot.TargetSecurity >= 1);
    }

    [Fact]
    public void Run_IsDeterministic()
    {
        var simulator = new HackingProgressionSimulator(new BalanceConfig());
        var scenario = CreateScenario(HackingProgressionStrategy.HackGrowWeaken);

        var first = simulator.Run(scenario).FinalSnapshot;
        var second = simulator.Run(scenario).FinalSnapshot;

        Assert.Equal(first.PlayerMoney, second.PlayerMoney, precision: 10);
        Assert.Equal(first.HackingExperience, second.HackingExperience, precision: 10);
        Assert.Equal(first.TargetMoney, second.TargetMoney, precision: 10);
        Assert.Equal(first.TargetSecurity, second.TargetSecurity, precision: 10);
    }

    [Fact]
    public void Run_StopsWhenTargetIsAboveCurrentHackingLevel()
    {
        var simulator = new HackingProgressionSimulator(new BalanceConfig());
        var scenario = CreateScenario(HackingProgressionStrategy.HackOnly) with
        {
            Target = CreateTarget(requiredLevel: 10)
        };

        var result = simulator.Run(scenario);

        Assert.Equal(HackingProgressionStopReason.TargetLocked, result.StopReason);
        Assert.Equal(TimeSpan.Zero, result.Elapsed);
        Assert.Equal(0, result.FinalSnapshot.CompletedHacks);
    }

    private static HackingProgressionScenario CreateScenario(HackingProgressionStrategy strategy)
        => new(
            "test scenario",
            strategy,
            CreateTarget(),
            TimeSpan.FromMinutes(10),
            TimeSpan.FromMinutes(1));

    private static HackingTarget CreateTarget(int requiredLevel = 1)
        => new(
            "test-server",
            50_000,
            50_000,
            5,
            1,
            1,
            requiredLevel,
            50);
}
