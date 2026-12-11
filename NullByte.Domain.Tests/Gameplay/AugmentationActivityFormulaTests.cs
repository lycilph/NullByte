using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class AugmentationActivityFormulaTests
{
    [Fact]
    public void ActivityFormulas_ApplyCrimeJobFactionAndSkillExperienceModifiers()
    {
        var modifiers = CreateModifiers(
            (AugmentationModifier.CrimeSuccess, 2),
            (AugmentationModifier.CrimeMoney, 3),
            (AugmentationModifier.JobSalary, 2),
            (AugmentationModifier.JobReputation, 4),
            (AugmentationModifier.FactionReputation, 5),
            (AugmentationModifier.HackingExperience, 2));
        var balance = new BalanceConfig();
        var baselineSkills = new SkillFormulas(balance);
        var enhancedSkills = new SkillFormulas(balance, modifiers);
        var baseline = new ActivityFormulas(balance, baselineSkills);
        var enhanced = new ActivityFormulas(balance, enhancedSkills, modifiers);
        var skills = new PlayerSkills();
        var crime = new CrimeDefinition(
            "test-crime", 10, 100, 1,
            ImmutableDictionary<SkillKind, double>.Empty,
            ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1));
        var rank = new JobRankDefinition(
            "Test rank", 10, 2, 0,
            ImmutableDictionary<SkillKind, int>.Empty,
            ImmutableDictionary<SkillKind, double>.Empty,
            ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1));

        Assert.Equal(baseline.CrimeChance(crime, skills) * 2, enhanced.CrimeChance(crime, skills));
        Assert.Equal(baseline.CrimeMoney(100, ActivityMode.Focused) * 3, enhanced.CrimeMoney(100, ActivityMode.Focused));
        Assert.Equal(baseline.JobSalary(10, ActivityMode.Focused) * 2, enhanced.JobSalary(10, ActivityMode.Focused));
        Assert.Equal(baseline.JobReputationPerSecond(rank, skills) * 4, enhanced.JobReputationPerSecond(rank, skills));
        Assert.Equal(20, enhanced.ApplySkillExperience(SkillKind.Hacking, 10));

        var baseFaction = baseline.FactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);
        var enhancedFaction = enhanced.FactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);
        Assert.Equal(baseFaction.ReputationPerSecond * 5, enhancedFaction.ReputationPerSecond);
        Assert.Equal(baseFaction.ExperiencePerSecond[SkillKind.Hacking] * 2, enhancedFaction.ExperiencePerSecond[SkillKind.Hacking]);
    }

    private static AugmentationModifiers CreateModifiers(params (AugmentationModifier Modifier, double Factor)[] effects)
    {
        var definition = new AugmentationDefinition(
            "test", "Test", "Test", [], 0, 0, [],
            effects.ToDictionary(x => x.Modifier, x => x.Factor));
        var catalog = new AugmentationCatalog([definition]);
        var state = new AugmentationState();
        state.RestoreInstalled([new KeyValuePair<string, int>("test", 1)], installCount: 1);
        return AugmentationModifiers.Calculate(catalog, state);
    }
}
