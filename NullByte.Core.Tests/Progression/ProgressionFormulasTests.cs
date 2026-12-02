using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Progression;

public sealed class ProgressionFormulasTests
{
    private static readonly BalanceConfig Balance = new();
    private readonly ProgressionFormulas formulas = new(Balance);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(499.9, 0, 0)]
    [InlineData(500, 0, 1)]
    [InlineData(1009.9, 0, 1)]          // the second point asks 510
    [InlineData(1010, 0, 2)]
    [InlineData(510, 1, 1)]             // starting from one point of favor, the next asks 510
    [InlineData(509.9, 1, 0)]
    public void Favor_asks_for_more_reputation_with_every_point(double reputation, double favor, double expected)
        => Assert.Equal(expected, formulas.CalculateFavorGain(reputation, favor));

    [Fact]
    public void Favor_gain_rejects_invalid_input()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => formulas.CalculateFavorGain(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => formulas.CalculateFavorGain(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => formulas.CalculateFavorGain(0, -1));
    }

    [Fact]
    public void Donations_need_the_configured_favor()
    {
        Assert.False(formulas.CanDonate(149.9));
        Assert.True(formulas.CanDonate(150));
    }

    [Fact]
    public void A_donation_buys_reputation_at_the_configured_rate()
        => Assert.Equal(2.5, formulas.CalculateDonationReputation(2_500_000), precision: 9);

    [Fact]
    public void The_price_of_an_augmentation_rises_with_every_augmentation_bought()
    {
        var boost = ProgressionTestWorld.AugmentationCatalog.Augmentations.Single(a => a.Name == "boost");

        Assert.Equal(1000, formulas.CalculateAugmentationPrice(boost, queuedCount: 0, ownedLevels: 0), precision: 6);
        Assert.Equal(1900, formulas.CalculateAugmentationPrice(boost, queuedCount: 1, ownedLevels: 0), precision: 6);
        Assert.Equal(3610, formulas.CalculateAugmentationPrice(boost, queuedCount: 2, ownedLevels: 0), precision: 6);
    }

    [Fact]
    public void A_repeatable_augmentation_gets_dearer_with_every_level()
    {
        var flux = ProgressionTestWorld.AugmentationCatalog.Augmentations.Single(a => a.Name == "flux");

        Assert.Equal(100 * 1.14, formulas.CalculateAugmentationPrice(flux, 0, ownedLevels: 1), precision: 6);
        Assert.Equal(10 * 1.14 * 1.14, formulas.CalculateAugmentationReputation(flux, ownedLevels: 2), precision: 6);
    }

    [Fact]
    public void Price_and_reputation_follow_the_balance_multipliers()
    {
        var scaled = new ProgressionFormulas(new BalanceConfig { AugmentationPriceMultiplier = 2, AugmentationReputationMultiplier = 3 });
        var boost = ProgressionTestWorld.AugmentationCatalog.Augmentations.Single(a => a.Name == "boost");

        Assert.Equal(2000, scaled.CalculateAugmentationPrice(boost, 0, 0), precision: 6);
        Assert.Equal(300, scaled.CalculateAugmentationReputation(boost, 0), precision: 6);
    }

    [Fact]
    public void Faction_reputation_modifier_raises_donations_and_work()
    {
        var modifiers = new PlayerModifiers(new Dictionary<ModifierKind, double> { [ModifierKind.FactionReputation] = 2.0 });
        var boosted = new ProgressionFormulas(Balance, modifiers);

        Assert.Equal(2.0, boosted.CalculateDonationReputation(1_000_000), precision: 9);

        var skills = new PlayerSkills();
        var plain = new ActivityFormulas(Balance).CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);
        var doubled = new ActivityFormulas(Balance, modifiers).CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);

        Assert.Equal(plain.ReputationPerSecond * 2, doubled.ReputationPerSecond, precision: 12);
    }
}

public sealed class FactionWorkRatesTests
{
    private static readonly BalanceConfig Balance = new();
    private readonly ActivityFormulas formulas = new(Balance);

    private static PlayerSkills SkillsAtLevel(SkillKind skill, int level)
    {
        var skills = new PlayerSkills();
        skills.AddExperience(skill, new SkillFormulas(Balance).CalculateExperienceForLevel(skill, level));

        return skills;
    }

    [Fact]
    public void Hacking_work_earns_reputation_in_proportion_to_the_hacking_level()
    {
        var level100 = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, SkillsAtLevel(SkillKind.Hacking, 100), 0, ActivityMode.Focused);
        var level200 = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, SkillsAtLevel(SkillKind.Hacking, 200), 0, ActivityMode.Focused);

        Assert.Equal(10.0 * 100 / 975, level100.ReputationPerSecond, precision: 9);
        Assert.Equal(level100.ReputationPerSecond * 2, level200.ReputationPerSecond, precision: 9);
        Assert.Equal(0, level100.MoneyPerSecond);
    }

    [Fact]
    public void Hacking_work_trains_only_hacking()
    {
        var rates = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, new PlayerSkills(), 0, ActivityMode.Focused);

        Assert.Equal([SkillKind.Hacking], rates.ExperiencePerSecond.Keys.ToArray());
        Assert.Equal(1.0, rates.ExperiencePerSecond[SkillKind.Hacking], precision: 9);
    }

    [Fact]
    public void Field_and_security_work_train_several_skills_and_pay_a_share_of_the_reputation()
    {
        var skills = new PlayerSkills();

        var field = formulas.CalculateFactionWorkRates(FactionWorkKind.Field, skills, 0, ActivityMode.Focused);
        var security = formulas.CalculateFactionWorkRates(FactionWorkKind.Security, skills, 0, ActivityMode.Focused);

        Assert.Equal(6, field.ExperiencePerSecond.Count);
        Assert.Equal(1.0, field.ExperiencePerSecond.Values.Sum(), precision: 9);
        Assert.Equal(1.0, security.ExperiencePerSecond.Values.Sum(), precision: 9);

        var hacking = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);

        // With every skill at level 1 the weighted level is 1 whatever the weights, so only the work's own share is left.
        Assert.Equal(hacking.ReputationPerSecond * Balance.FactionFieldWorkFactor, field.ReputationPerSecond, precision: 12);
        Assert.Equal(hacking.ReputationPerSecond * Balance.FactionSecurityWorkFactor, security.ReputationPerSecond, precision: 12);
    }

    [Fact]
    public void Favor_raises_the_reputation_one_percent_per_point()
    {
        var skills = SkillsAtLevel(SkillKind.Hacking, 100);

        var none = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);
        var some = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 50, ActivityMode.Focused);

        Assert.Equal(none.ReputationPerSecond * 1.5, some.ReputationPerSecond, precision: 9);
    }

    [Fact]
    public void In_the_background_the_rewards_are_reduced()
    {
        var skills = SkillsAtLevel(SkillKind.Hacking, 100);

        var focused = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Focused);
        var background = formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 0, ActivityMode.Background);

        Assert.Equal(focused.ReputationPerSecond * Balance.UnfocusedRewardFactor, background.ReputationPerSecond, precision: 9);
        Assert.Equal(focused.ExperiencePerSecond[SkillKind.Hacking] * Balance.UnfocusedRewardFactor, background.ExperiencePerSecond[SkillKind.Hacking], precision: 9);
    }

    [Fact]
    public void An_experience_modifier_raises_the_experience_of_faction_work()
    {
        var modifiers = new PlayerModifiers(new Dictionary<ModifierKind, double> { [ModifierKind.HackingExperience] = 1.5 });
        var boosted = new ActivityFormulas(Balance, modifiers);

        var rates = boosted.CalculateFactionWorkRates(FactionWorkKind.Hacking, new PlayerSkills(), 0, ActivityMode.Focused);

        Assert.Equal(1.5, rates.ExperiencePerSecond[SkillKind.Hacking], precision: 9);
    }

    [Fact]
    public void The_generic_overload_computes_the_rates_of_faction_work_from_the_activity()
    {
        var faction = ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "alpha");
        var activity = new FactionWorkActivity(faction, FactionWorkKind.Hacking, favor: 10, ActivityMode.Focused);
        var skills = SkillsAtLevel(SkillKind.Hacking, 100);

        var rates = formulas.CalculateRates(activity, skills);

        Assert.Equal(formulas.CalculateFactionWorkRates(FactionWorkKind.Hacking, skills, 10, ActivityMode.Focused).ReputationPerSecond, rates.ReputationPerSecond);
    }

    [Fact]
    public void Faction_work_needs_a_kind_the_faction_offers()
    {
        var gamma = ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "gamma");

        Assert.Throws<ArgumentException>(() => new FactionWorkActivity(gamma, FactionWorkKind.Hacking, 0, ActivityMode.Focused));
    }
}

public sealed class PlayerModifierTests
{
    private static readonly BalanceConfig Balance = new();

    [Fact]
    public void Without_augmentations_every_multiplier_is_one()
    {
        foreach (var kind in Enum.GetValues<ModifierKind>())
            Assert.Equal(1.0, PlayerModifiers.None.Get(kind));
    }

    [Fact]
    public void Installed_augmentations_multiply_together_and_repeatable_ones_count_per_level()
    {
        var state = new AugmentationState();
        state.SetInstalled("boost", 1);
        state.SetInstalled("boost-two", 1);
        state.SetInstalled("flux", 3);

        var modifiers = PlayerModifiers.From(ProgressionTestWorld.AugmentationCatalog, state);

        Assert.Equal(1.5 * 1.2 * Math.Pow(1.1, 3), modifiers.Get(ModifierKind.HackingSkill), precision: 9);
        Assert.Equal(2.0, modifiers.Get(ModifierKind.HackingMoney), precision: 9);
        Assert.Equal(1.0, modifiers.Get(ModifierKind.JobSalary));
    }

    [Fact]
    public void Queued_augmentations_do_nothing_until_installed()
    {
        var state = new AugmentationState();
        state.Queue("boost");

        Assert.Equal(1.0, PlayerModifiers.From(ProgressionTestWorld.AugmentationCatalog, state).Get(ModifierKind.HackingSkill));
    }

    [Fact]
    public void An_augmentation_the_game_no_longer_has_is_ignored()
    {
        var state = new AugmentationState();
        state.SetInstalled("removed-in-a-later-version", 1);

        Assert.Equal(1.0, PlayerModifiers.From(ProgressionTestWorld.AugmentationCatalog, state).Get(ModifierKind.HackingSkill));
    }

    [Fact]
    public void A_multiplier_must_be_positive_and_finite()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerModifiers(new Dictionary<ModifierKind, double> { [ModifierKind.JobSalary] = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerModifiers(new Dictionary<ModifierKind, double> { [ModifierKind.JobSalary] = double.NaN }));
    }

    [Fact]
    public void A_skill_modifier_raises_the_level_and_lowers_the_experience_needed()
    {
        var plain = new SkillFormulas(Balance);
        var boosted = new SkillFormulas(Balance, new PlayerModifiers(new Dictionary<ModifierKind, double> { [ModifierKind.HackingSkill] = 1.5 }));

        Assert.True(boosted.CalculateLevel(SkillKind.Hacking, 5000) > plain.CalculateLevel(SkillKind.Hacking, 5000));
        Assert.True(boosted.CalculateExperienceForLevel(SkillKind.Hacking, 100) < plain.CalculateExperienceForLevel(SkillKind.Hacking, 100));
        Assert.Equal(plain.CalculateLevel(SkillKind.Strength, 5000), boosted.CalculateLevel(SkillKind.Strength, 5000));

        // The level it gives is really reached at the experience it asks for.
        var needed = boosted.CalculateExperienceForLevel(SkillKind.Hacking, 100);
        Assert.Equal(100, boosted.CalculateLevel(SkillKind.Hacking, needed));
    }

    [Fact]
    public void Hacking_modifiers_change_the_chance_the_money_and_the_duration()
    {
        var server = TestServers.Create("target", maximumMoney: 1_000_000, requiredHackingLevel: 10, baseDifficulty: 10, startingSecurity: 20, minimumSecurity: 1, growthParameter: 20, hasRootAccess: true);
        var player = new Player(TestServers.Home().Id, 0);
        player.Skills.AddExperience(SkillKind.Hacking, new SkillFormulas(Balance).CalculateExperienceForLevel(SkillKind.Hacking, 20));

        var skills = new SkillFormulas(Balance);
        var plain = new ServerOperationFormulas(Balance, skills);
        var boosted = new ServerOperationFormulas(Balance, skills, new PlayerModifiers(new Dictionary<ModifierKind, double>
        {
            [ModifierKind.HackingChance] = 1.1,
            [ModifierKind.HackingMoney] = 2.0,
            [ModifierKind.HackingSpeed] = 2.0,
            [ModifierKind.HackingGrow] = 1.5,
            [ModifierKind.HackingExperience] = 3.0
        }));

        Assert.Equal(Math.Min(1.0, plain.CalculateHackChance(player, server) * 1.1), boosted.CalculateHackChance(player, server), precision: 9);
        Assert.Equal(plain.CalculateHackPercent(player, server) * 2, boosted.CalculateHackPercent(player, server), precision: 9);
        Assert.Equal(plain.CalculateHackDuration(player, server).TotalSeconds / 2, boosted.CalculateHackDuration(player, server).TotalSeconds, precision: 6);
        Assert.True(boosted.CalculateGrowthFactor(server) > plain.CalculateGrowthFactor(server));
        Assert.Equal(plain.CalculateHackingExperience(server) * 3, boosted.CalculateHackingExperience(server), precision: 9);
    }

    [Fact]
    public void Botnet_modifiers_change_production_and_cost()
    {
        var plain = new BotnetFormulas(Balance);
        var boosted = new BotnetFormulas(Balance, new PlayerModifiers(new Dictionary<ModifierKind, double>
        {
            [ModifierKind.BotnetProduction] = 1.5,
            [ModifierKind.BotnetCost] = 0.5
        }));

        Assert.Equal(plain.CalculateProduction(10, 4, 2) * 1.5, boosted.CalculateProduction(10, 4, 2), precision: 9);
        Assert.Equal(plain.CalculateNodePurchaseCost(3) * 0.5, boosted.CalculateNodePurchaseCost(3), precision: 9);
        Assert.Equal(plain.CalculateLevelUpgradeCost(5) * 0.5, boosted.CalculateLevelUpgradeCost(5), precision: 9);
        Assert.Equal(plain.CalculateRamUpgradeCost(8) * 0.5, boosted.CalculateRamUpgradeCost(8), precision: 9);
        Assert.Equal(plain.CalculateCoreUpgradeCost(2) * 0.5, boosted.CalculateCoreUpgradeCost(2), precision: 9);
    }

    [Fact]
    public void Job_and_crime_modifiers_change_what_they_give()
    {
        var company = ActivityTestWorld.Catalog.Companies[0];
        var rank = company.Careers[0].Ranks[0];
        var skills = new PlayerSkills();

        var plain = new ActivityFormulas(Balance);
        var boosted = new ActivityFormulas(Balance, new PlayerModifiers(new Dictionary<ModifierKind, double>
        {
            [ModifierKind.JobSalary] = 2.0,
            [ModifierKind.JobReputation] = 3.0,
            [ModifierKind.CrimeMoney] = 4.0,
            [ModifierKind.CrimeSuccess] = 0.5,
            [ModifierKind.StrengthExperience] = 5.0
        }));

        var plainJob = plain.CalculateJobRates(rank, skills, ActivityMode.Focused);
        var boostedJob = boosted.CalculateJobRates(rank, skills, ActivityMode.Focused);

        Assert.Equal(plainJob.MoneyPerSecond * 2, boostedJob.MoneyPerSecond, precision: 9);
        Assert.Equal(plainJob.ReputationPerSecond * 3, boostedJob.ReputationPerSecond, precision: 9);

        var crime = ActivityTestWorld.Catalog.Crimes.First(c => c.Money > 0);
        Assert.Equal(plain.CalculateCrimeRewards(crime, ActivityMode.Focused, true).Money * 4, boosted.CalculateCrimeRewards(crime, ActivityMode.Focused, true).Money, precision: 9);
        Assert.Equal(plain.CalculateCrimeSuccessChance(crime, skills) * 0.5, boosted.CalculateCrimeSuccessChance(crime, skills), precision: 9);
    }
}
