using NullByte.Domain.Gameplay;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class CloudServerFormulasTests
{
    [Theory]
    [InlineData(0, 100_000)]
    [InlineData(1, 200_000)]
    [InlineData(2, 400_000)]
    public void CalculateServerCost_DoublesForEachExistingServer(int existing, double expected)
        => Assert.Equal(expected, new CloudServerFormulas(new BalanceConfig()).CalculateServerCost(existing));

    [Fact]
    public void CalculateServerCost_UsesConfiguredValues()
    {
        var formulas = new CloudServerFormulas(new BalanceConfig
        {
            CloudServerBaseCost = 250,
            CloudServerCostGrowth = 3
        });

        Assert.Equal(2_250, formulas.CalculateServerCost(2));
    }

    [Theory]
    [InlineData(8, 16, 50_000)]
    [InlineData(16, 32, 100_000)]
    [InlineData(8, 32, 150_000)]
    [InlineData(8, 256, 1_550_000)]
    public void CalculateRamUpgradeCost_SumsEachIntermediateTier(int current, int next, double expected)
        => Assert.Equal(expected, new CloudServerFormulas(new BalanceConfig()).CalculateRamUpgradeCost(current, next));

    [Fact]
    public void CalculateRamUpgradeCost_UsesConfiguredValues()
    {
        var formulas = new CloudServerFormulas(new BalanceConfig
        {
            CloudServerRamUpgradeBaseCost = 10,
            CloudServerRamUpgradeCostGrowth = 3
        });

        Assert.Equal(40, formulas.CalculateRamUpgradeCost(8, 32));
    }

    [Theory]
    [InlineData(4, 8)]
    [InlineData(8, 8)]
    [InlineData(8, 24)]
    [InlineData(256, 512)]
    public void CalculateRamUpgradeCost_RejectsUnsupportedOrNonIncreasingTiers(int current, int next)
    {
        var formulas = new CloudServerFormulas(new BalanceConfig());

        Assert.Throws<ArgumentOutOfRangeException>(() => formulas.CalculateRamUpgradeCost(current, next));
    }

    [Fact]
    public void CalculateServerCostAtRamTier_IncludesIntermediateUpgradeCosts()
    {
        var formulas = new CloudServerFormulas(new BalanceConfig());

        Assert.Equal(100_000, formulas.CalculateServerCost(0, 8));
        Assert.Equal(250_000, formulas.CalculateServerCost(0, 32));
        Assert.Equal(350_000, formulas.CalculateServerCost(1, 32));
    }

    [Fact]
    public void TryGetNextTier_ReturnsNextSupportedTierOrFalseAtMaximum()
    {
        Assert.True(CloudServerFormulas.TryGetNextTier(8, out var next));
        Assert.Equal(16, next);
        Assert.False(CloudServerFormulas.TryGetNextTier(256, out _));
        Assert.False(CloudServerFormulas.TryGetNextTier(24, out _));
    }

    [Fact]
    public void Constructor_RejectsInvalidConfiguration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CloudServerFormulas(new BalanceConfig { CloudServerMaxCount = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CloudServerFormulas(new BalanceConfig { CloudServerCostGrowth = 0.5 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CloudServerFormulas(new BalanceConfig { CloudServerRamUpgradeBaseCost = double.NaN }));
    }
}
