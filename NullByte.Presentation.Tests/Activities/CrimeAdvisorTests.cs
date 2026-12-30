using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class CrimeAdvisorTests
{
    private static ImmutableDictionary<string, double> Map(params (string Key, double Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static CrimeQueryResult Crime(
        string id,
        string name,
        double chance = 0.5d,
        decimal money = 100m,
        double durationSeconds = 10d,
        ImmutableDictionary<string, double>? weights = null) =>
        new(
            id,
            name,
            "Description",
            TimeSpan.FromSeconds(durationSeconds),
            chance,
            money,
            Map((SkillIds.Hacking, 1d)),
            Map((SkillIds.Hacking, 0.5d)),
            weights ?? Map((SkillIds.Hacking, 1d)));

    private static CrimeQueryResult Crime(
        ImmutableDictionary<string, double>? weights = null,
        double chance = 0.5d,
        decimal money = 100m,
        double durationSeconds = 10d) =>
        Crime("crime", "Crime", chance, money, durationSeconds, weights);

    private static SkillView Skill(string id, double experience, double nextLevel) =>
        new(id, 1, experience, 0d, nextLevel);

    [Theory]
    [InlineData(0.5d, CrimeRisk.Low)]
    [InlineData(0.75d, CrimeRisk.Low)]
    [InlineData(0.4999d, CrimeRisk.Medium)]
    [InlineData(0.15d, CrimeRisk.Medium)]
    [InlineData(0.1499d, CrimeRisk.High)]
    [InlineData(0d, CrimeRisk.High)]
    public void Risk_UsesBoundariesAtFifteenAndFiftyPercent(double chance, CrimeRisk expected)
    {
        Assert.Equal(expected, CrimeAdvisor.Risk(chance));
    }

    [Fact]
    public void AveragePayoutPerSecond_IsChanceTimesRewardOverDuration()
    {
        var crime = Crime("c", "Crime", chance: 0.25d, money: 800m, durationSeconds: 40d);

        Assert.Equal(5d, CrimeAdvisor.AveragePayoutPerSecond(crime), 6);
        Assert.Equal(0d, CrimeAdvisor.AveragePayoutPerSecond(crime with { Duration = TimeSpan.Zero }));
    }

    [Fact]
    public void Sort_OrdersByAverageThenNameThenId()
    {
        var low = Crime("low", "Low", chance: 0.1d, money: 100m, durationSeconds: 10d);
        var beta = Crime("beta-id", "beta", chance: 0.5d, money: 100m, durationSeconds: 10d);
        var alpha = Crime("alpha-id", "Alpha", chance: 0.5d, money: 100m, durationSeconds: 10d);
        var firstId = Crime("a-id", "Same", chance: 0.5d, money: 100m, durationSeconds: 10d);
        var secondId = Crime("b-id", "Same", chance: 0.5d, money: 100m, durationSeconds: 10d);

        var sorted = CrimeAdvisor.Sort([low, beta, secondId, alpha, firstId]);

        Assert.Equal(["alpha-id", "beta-id", "a-id", "b-id", "low"], sorted.Select(crime => crime.Id));
    }

    [Fact]
    public void FindWeakSpot_ChoosesBestOddsPerExperienceAndTieBreaksByWeightThenSkillOrder()
    {
        var crime = Crime(weights: Map(
            (SkillIds.Hacking, 1d),
            (SkillIds.Strength, 4d),
            (SkillIds.Dexterity, 3d),
            (SkillIds.Agility, 3d)));
        var skills = new Dictionary<string, SkillView>(StringComparer.Ordinal)
        {
            [SkillIds.Hacking] = Skill(SkillIds.Hacking, 90d, 100d),
            [SkillIds.Strength] = Skill(SkillIds.Strength, 90d, 100d),
            [SkillIds.Dexterity] = Skill(SkillIds.Dexterity, 50d, 100d),
            [SkillIds.Agility] = Skill(SkillIds.Agility, 50d, 100d)
        };

        var best = CrimeAdvisor.FindWeakSpot(crime, skills);

        Assert.NotNull(best);
        Assert.Equal(SkillIds.Strength, best.SkillId);
        Assert.Equal(0.4d, best.Score, 6);

        var tied = new Dictionary<string, SkillView>(StringComparer.Ordinal)
        {
            [SkillIds.Strength] = Skill(SkillIds.Strength, 90d, 100d),
            [SkillIds.Dexterity] = Skill(SkillIds.Dexterity, 80d, 100d),
            [SkillIds.Agility] = Skill(SkillIds.Agility, 80d, 100d)
        };
        var tieCrime = Crime(weights: Map(
            (SkillIds.Strength, 1d),
            (SkillIds.Dexterity, 2d),
            (SkillIds.Agility, 2d)));
        Assert.Equal(SkillIds.Dexterity, CrimeAdvisor.FindWeakSpot(tieCrime, tied)!.SkillId);

        var weightCrime = Crime(weights: Map(
            (SkillIds.Dexterity, 1d),
            (SkillIds.Agility, 2d)));
        var weightSkills = new Dictionary<string, SkillView>(StringComparer.Ordinal)
        {
            [SkillIds.Dexterity] = Skill(SkillIds.Dexterity, 80d, 100d),
            [SkillIds.Agility] = Skill(SkillIds.Agility, 60d, 100d)
        };
        Assert.Equal(SkillIds.Agility, CrimeAdvisor.FindWeakSpot(weightCrime, weightSkills)!.SkillId);
    }

    [Fact]
    public void FindWeakSpot_SkipsInvalidCandidatesAndHidesAtCertainSuccess()
    {
        var crime = Crime(weights: Map(
            (SkillIds.Hacking, 0d),
            (SkillIds.Strength, -1d),
            (SkillIds.Dexterity, 1d),
            (SkillIds.Agility, 1d)));
        var skills = new Dictionary<string, SkillView>(StringComparer.Ordinal)
        {
            [SkillIds.Hacking] = Skill(SkillIds.Hacking, 0d, 100d),
            [SkillIds.Strength] = Skill(SkillIds.Strength, 0d, 100d),
            [SkillIds.Dexterity] = Skill(SkillIds.Dexterity, 100d, 100d),
            [SkillIds.Agility] = Skill(SkillIds.Agility, 150d, 100d)
        };

        Assert.Null(CrimeAdvisor.FindWeakSpot(crime, skills));

        var certain = Crime(chance: 1d, weights: Map((SkillIds.Dexterity, 1d)));
        var available = new Dictionary<string, SkillView>(StringComparer.Ordinal)
        {
            [SkillIds.Dexterity] = Skill(SkillIds.Dexterity, 50d, 100d)
        };
        Assert.Null(CrimeAdvisor.FindWeakSpot(certain, available));
    }

    [Fact]
    public void WeightShare_NormalizesWeightsAndGuardsZeroTotal()
    {
        var crime = Crime(weights: Map((SkillIds.Strength, 1d), (SkillIds.Defense, 3d)));

        Assert.Equal(0.75d, CrimeAdvisor.WeightShare(crime, SkillIds.Defense), 6);
        Assert.Equal(0d, CrimeAdvisor.WeightShare(crime, SkillIds.Hacking));

        var zero = Crime(weights: Map((SkillIds.Strength, 0d)));
        Assert.Equal(0d, CrimeAdvisor.WeightShare(zero, SkillIds.Strength));
    }
}
