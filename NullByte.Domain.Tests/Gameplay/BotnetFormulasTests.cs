using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class BotnetFormulasTests
{
    private readonly BotnetFormulas formulas = new(new BalanceConfig());

    [Fact]
    public void CalculateNodeProduction_InitialNode_ProducesLegacyBaseRate()
    {
        var node = new BotnetNode();

        Assert.Equal(1.5, formulas.CalculateNodeProduction(node));
    }

    [Fact]
    public void CalculateProduction_AppliesLevelRamAndCoreFactors()
    {
        var expected = 2 * 1.5 * Math.Pow(1.035, 3) * (8 / 6.0);

        Assert.Equal(expected, formulas.CalculateProduction(2, 4, 3), 10);
    }

    [Fact]
    public void CalculateNodePurchaseCost_GrowsByLegacyFactor()
    {
        Assert.Equal(1_000d, formulas.CalculateNodePurchaseCost(0));
        Assert.Equal(1_850d, formulas.CalculateNodePurchaseCost(1));
    }

    [Fact]
    public void CalculateUpgradeCost_InitialNodeMatchesLegacyPrices()
    {
        var node = new BotnetNode();

        Assert.Equal(500d, formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Level));
        Assert.Equal(30_000d, formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Ram));
        Assert.Equal(500_000d, formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Cores));
    }

    [Fact]
    public void CalculateUpgradeCost_NodeAtEachCap_ReturnsNull()
    {
        var node = new BotnetNode(200, 64, 16);

        Assert.Null(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Level));
        Assert.Null(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Ram));
        Assert.Null(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Cores));
    }
}
