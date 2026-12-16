using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class AugmentationFormulaIntegrationTests
{
    [Fact]
    public void ServerOperationFormulas_ApplyHackingChanceMoneySpeedGrowAndExperienceModifiers()
    {
        var modifiers = CreateModifiers(
            (AugmentationEffectKind.HackingChance, 1.5),
            (AugmentationEffectKind.HackingMoney, 1.5),
            (AugmentationEffectKind.HackingSpeed, 2),
            (AugmentationEffectKind.HackingGrow, 2),
            (AugmentationEffectKind.HackingExperience, 2));
        var balance = new BalanceConfig();
        var player = new Player(0);
        player.Skills.AddExperience(SkillKind.Hacking, 100_000);
        var server = CreateServer();
        var baseline = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var enhancedSkills = new SkillFormulas(balance, modifiers);
        var enhanced = new ServerOperationFormulas(balance, enhancedSkills, modifiers);

        Assert.True(enhanced.CalculateHackChance(player, server) >= baseline.CalculateHackChance(player, server));
        Assert.True(enhanced.CalculateHackPercent(player, server) >= baseline.CalculateHackPercent(player, server));
        Assert.True(enhanced.CalculateHackDuration(player, server) < baseline.CalculateHackDuration(player, server));
        Assert.Equal(baseline.CalculateHackingExperience(server) * 2, enhanced.CalculateHackingExperience(server), 8);
        Assert.True(enhanced.CalculateGrowthAmount(server) > baseline.CalculateGrowthAmount(server));
    }

    [Fact]
    public void BotnetFormulas_ApplyProductionAndCostModifiers()
    {
        var modifiers = CreateModifiers(
            (AugmentationEffectKind.BotnetProduction, 2),
            (AugmentationEffectKind.BotnetCost, 2));
        var balance = new BalanceConfig();
        var baseline = new BotnetFormulas(balance);
        var enhanced = new BotnetFormulas(balance, modifiers);
        var node = new BotnetNode();

        Assert.Equal(baseline.CalculateNodeProduction(node) * 2, enhanced.CalculateNodeProduction(node));
        Assert.Equal(baseline.CalculateNodePurchaseCost(0) / 2, enhanced.CalculateNodePurchaseCost(0));
        Assert.Equal(baseline.CalculateLevelUpgradeCost(1) / 2, enhanced.CalculateLevelUpgradeCost(1));
    }

    private static AugmentationModifiers CreateModifiers(params (AugmentationEffectKind Modifier, double Factor)[] effects)
    {
        var definition = new Augmentation(
            "test", "Test", "Test", [], 0, 0, [],
            effects.ToDictionary(x => x.Modifier, x => x.Factor));
        var catalog = new AugmentationCatalog([definition]);
        var state = new AugmentationState();
        state.RestoreInstalled([new KeyValuePair<string, int>("test", 1)], installCount: 1);
        return AugmentationModifiers.Calculate(catalog, state);
    }

    private static Server CreateServer()
        => new(new ServerId(Guid.NewGuid()), "target", 500, 1_000, 1, 1, 8,
            hasRootAccess: true, baseDifficulty: 10, requiredHackingLevel: 1, growthParameter: 50);
}
