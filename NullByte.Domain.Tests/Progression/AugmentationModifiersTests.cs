using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Tests.Progression;

public sealed class AugmentationModifiersTests
{
    [Fact]
    public void Calculate_CombinesInstalledEffectsMultiplicativelyAndRaisesThemToInstalledLevel()
    {
        var catalog = new AugmentationCatalog(
        [
            CreateAugmentation("first", (AugmentationModifier.HackingSkill, 1.1)),
            CreateAugmentation("repeatable", (AugmentationModifier.HackingSkill, 1.2))
        ]);
        var state = new AugmentationState();
        state.RestoreInstalled(
        [
            new KeyValuePair<string, int>("first", 1),
            new KeyValuePair<string, int>("repeatable", 2),
            new KeyValuePair<string, int>("unknown-legacy-item", 4)
        ], installCount: 1);

        var modifiers = AugmentationModifiers.Calculate(catalog, state);

        Assert.Equal(1.1 * Math.Pow(1.2, 2), modifiers.Get(AugmentationModifier.HackingSkill), 10);
        Assert.Equal(1, modifiers.Get(AugmentationModifier.BotnetProduction));
    }

    [Fact]
    public void Calculate_QueuedAugmentationsDoNotAffectModifiers()
    {
        var catalog = new AugmentationCatalog([CreateAugmentation("queued", (AugmentationModifier.HackingChance, 5))]);
        var state = new AugmentationState();
        state.Queue("queued");

        var modifiers = AugmentationModifiers.Calculate(catalog, state);

        Assert.Equal(1, modifiers.Get(AugmentationModifier.HackingChance));
    }

    [Fact]
    public void Calculate_InstalledSkillModifiersAffectSkillLevelsAndExperience()
    {
        var catalog = new AugmentationCatalog(
        [
            CreateAugmentation("skill", (AugmentationModifier.HackingSkill, 1.5),
                (AugmentationModifier.HackingExperience, 2))
        ]);
        var state = new AugmentationState();
        state.RestoreInstalled([new KeyValuePair<string, int>("skill", 1)], installCount: 1);
        var modifiers = AugmentationModifiers.Calculate(catalog, state);
        var baseline = new SkillFormulas(new BalanceConfig());
        var enhanced = new SkillFormulas(new BalanceConfig(), modifiers);

        Assert.True(enhanced.CalculateLevel(SkillKind.Hacking, 10_000) > baseline.CalculateLevel(SkillKind.Hacking, 10_000));
        Assert.True(enhanced.CalculateExperienceForLevel(SkillKind.Hacking, 20)
            < baseline.CalculateExperienceForLevel(SkillKind.Hacking, 20));
        Assert.Equal(20, enhanced.ApplyExperienceModifier(SkillKind.Hacking, 10));
    }

    private static AugmentationDefinition CreateAugmentation(
        string id,
        params (AugmentationModifier Modifier, double Factor)[] effects)
        => new(id, id, id, [], 0, 0, [], effects.ToDictionary(x => x.Modifier, x => x.Factor));
}
