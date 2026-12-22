using NullByte.Core.Gameplay;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class BalanceConfigTests
{
    [Fact]
    public void GameSetup_InvalidBalanceValues_AreRejected()
    {
        var invalidBalances = new (string Name, BalanceConfig Balance)[]
        {
            ("negative chance factor", TestBalance.Default with { HackChanceSkillFactor = -0.1d }),
            ("non-finite chance multiplier", TestBalance.Default with { HackingChanceMultiplier = double.NaN }),
            ("zero hack balance factor", TestBalance.Default with { HackBalanceFactor = 0d }),
            ("negative money multiplier", TestBalance.Default with { HackingMoneyMultiplier = -1d }),
            ("zero time multiplier", TestBalance.Default with { HackTimeMultiplier = 0d }),
            ("zero skill logarithm", TestBalance.Default with { SkillLogarithmMultiplier = 0d }),
            ("unfocused reward above one", TestBalance.Default with { UnfocusedRewardFactor = 1.1d }),
            ("negative class cost", TestBalance.Default with { ClassCostMultiplier = -0.1m }),
            ("zero faction divisor", TestBalance.Default with { FactionReputationSkillDivisor = 0d }),
            ("favor growth below one", TestBalance.Default with { FavorReputationGrowth = 0.5d }),
            ("negative augmentation price multiplier", TestBalance.Default with { AugmentationPriceMultiplier = -1d }),
            ("queue growth below one", TestBalance.Default with { AugmentationQueuePriceGrowth = 0.5d }),
            ("negative grow security increase", TestBalance.Default with { GrowSecurityIncrease = -0.1d }),
            ("non-finite weaken security decrease", TestBalance.Default with { WeakenSecurityDecrease = double.NaN }),
            ("zero grow duration multiplier", TestBalance.Default with { GrowDurationMultiplier = 0d }),
            ("zero weaken duration multiplier", TestBalance.Default with { WeakenDurationMultiplier = 0d }),
            ("zero backdoor duration multiplier", TestBalance.Default with { BackdoorDurationMultiplier = 0d }),
            ("zero analyze duration", TestBalance.Default with { AnalyzeDurationSeconds = 0d }),
            ("non-finite analyze duration", TestBalance.Default with { AnalyzeDurationSeconds = double.PositiveInfinity }),
            ("analyze duration exceeding TimeSpan", TestBalance.Default with { AnalyzeDurationSeconds = TimeSpan.MaxValue.TotalSeconds + 1d }),
            ("negative server growth increment", TestBalance.Default with { ServerBaseGrowthIncrement = -0.1d }),
            ("maximum growth rate below one", TestBalance.Default with { ServerMaximumGrowthRate = 0.5d }),
            ("zero server growth multiplier", TestBalance.Default with { ServerGrowthMultiplier = 0d })
        };

        foreach (var (name, balance) in invalidBalances)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TestGame.CreateEngine(TestSetup.Starter with { Balance = balance }));
            Assert.False(string.IsNullOrWhiteSpace(name));
        }
    }
}
