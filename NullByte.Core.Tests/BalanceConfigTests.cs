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
            ("queue growth below one", TestBalance.Default with { AugmentationQueuePriceGrowth = 0.5d })
        };

        foreach (var (name, balance) in invalidBalances)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TestGame.CreateEngine(TestSetup.Starter with { Balance = balance }));
            Assert.False(string.IsNullOrWhiteSpace(name));
        }
    }
}
