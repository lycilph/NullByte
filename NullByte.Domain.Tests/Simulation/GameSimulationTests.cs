using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using NullByte.Domain.Simulation;

namespace NullByte.Domain.Tests.Simulation;

public sealed class GameSimulationTests
{
    [Fact]
    public void Advance_NullGameState_ThrowsArgumentNullException()
    {
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0.5, ActivityCatalog.Empty);

        Assert.Throws<ArgumentNullException>(() => simulation.Advance(null!, TimeSpan.FromMilliseconds(50)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Advance_NonPositiveDuration_ThrowsArgumentOutOfRangeException(int milliseconds)
    {
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0.5, ActivityCatalog.Empty);
        var state = new GameState(new Player(1000m), new Network(), DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => simulation.Advance(state, TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Fact]
    public void Advance_ValidStateAndDuration_Completes()
    {
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0.5, ActivityCatalog.Empty);
        var state = new GameState(new Player(1000m), new Network(), DateTimeOffset.UnixEpoch);

        var facts = simulation.Advance(state, TimeSpan.FromMilliseconds(50));

        Assert.Empty(facts);
    }

    [Fact]
    public void Advance_LifetimeEarningsWouldOverflow_LeavesPlayerAndBotnetUnchanged()
    {
        const double initialTotalEarned = double.MaxValue - 1e299;
        var botnet = new Botnet();
        botnet.Restore([new BotnetNode()], initialTotalEarned);
        var state = new GameState(new Player(0m), new Network(), DateTimeOffset.UnixEpoch, botnet: botnet);
        var formulas = new BotnetFormulas(new BalanceConfig { BotnetProductionPerLevel = 1e300 });
        var simulation = new GameSimulation(formulas, new BalanceConfig(), () => 0.5, ActivityCatalog.Empty);

        Assert.Throws<OverflowException>(() => simulation.Advance(state, TimeSpan.FromSeconds(1)));

        Assert.Equal(0m, state.Player.Money);
        Assert.Equal(initialTotalEarned, state.Botnet.TotalEarned);
    }

    [Fact]
    public void Advance_BackgroundStudy_AppliesRewardFactorAndCourseCost()
    {
        var state = new GameState(new Player(1000m), new Network(), DateTimeOffset.UnixEpoch);
        state.Activities.TryStart(new Activity(ActivityKind.Study, "algorithms", ActivityMode.Background, facilityId: "rothman-university"));
        var skills = System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 2);
        var catalog = new ActivityCatalog(
            [new CourseDefinition("algorithms", ActivityKind.Study, 40, skills)],
            [new FacilityDefinition("rothman-university", ActivityKind.Study, 1, 1)],
            [],
            []);
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0.5, catalog);

        simulation.Advance(state, TimeSpan.FromSeconds(1));

        Assert.Equal(960m, state.Player.Money);
        Assert.Equal(1.6, state.Player.Skills.GetExperience(SkillKind.Hacking), 6);
        Assert.Equal(1, state.Activities.Current!.Elapsed.TotalSeconds);
    }

    [Fact]
    public void Advance_SingleCrime_ResolvesOneAttemptAndRecordsCompletion()
    {
        var state = new GameState(new Player(0m), new Network(), DateTimeOffset.UnixEpoch);
        state.Activities.TryStart(new Activity(ActivityKind.Crime, "shoplift", ActivityMode.Background, 2, repeat: false));
        var skills = System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Dexterity, 1);
        var catalog = new ActivityCatalog(
            [],
            [],
            [],
            [new CrimeDefinition("shoplift", 2, 300, .05, skills, skills)]);
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0, catalog);

        var facts = simulation.Advance(state, TimeSpan.FromSeconds(2));

        Assert.Null(state.Activities.Current);
        Assert.Equal(ActivityLifecycle.Completed, state.Activities.LastActivity!.Lifecycle);
        Assert.Equal(1, state.Activities.LastActivity.Attempts);
        Assert.Equal(1, state.Activities.LastActivity.Successes);
        Assert.Equal(240m, state.Player.Money);
        var fact = Assert.IsType<CrimeAttemptResolvedFact>(Assert.Single(facts));
        Assert.Equal(GameFactIds.CrimeAttemptResolved, fact.Id);
        Assert.Equal("shoplift", fact.CrimeId);
        Assert.True(fact.Succeeded);
        Assert.Equal(240m, fact.Reward);
    }


    [Fact]
    public void Advance_UnsuccessfulCrimeAttempt_EmitsOutcomeFactWithoutReward()
    {
        var state = new GameState(new Player(0m), new Network(), DateTimeOffset.UnixEpoch);
        state.Activities.TryStart(new Activity(ActivityKind.Crime, "shoplift", ActivityMode.Background, 2, repeat: false));
        var skills = System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Dexterity, 1);
        var catalog = new ActivityCatalog(
            [],
            [],
            [],
            [new CrimeDefinition("shoplift", 2, 300, .05, skills, skills)]);
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 1, catalog);

        var facts = simulation.Advance(state, TimeSpan.FromSeconds(2));

        var fact = Assert.IsType<CrimeAttemptResolvedFact>(Assert.Single(facts));
        Assert.False(fact.Succeeded);
        Assert.Equal(0m, fact.Reward);
        Assert.Equal(0m, state.Player.Money);
        Assert.Equal(1, state.Activities.LastActivity!.Attempts);
        Assert.Equal(0, state.Activities.LastActivity.Successes);
    }

    [Fact]
    public void Advance_FactionFieldWork_AwardsWeightedExperienceAndReputationWithoutMoney()
    {
        var balance = new BalanceConfig();
        var state = new GameState(new Player(1234m), new Network(), DateTimeOffset.UnixEpoch);
        state.Factions.AddFavor("ghostline", 10);
        state.Activities.TryStart(new Activity(
            ActivityKind.FactionWork,
            "ghostline",
            ActivityMode.Focused,
            factionWorkKind: FactionWorkKind.Field,
            factionFavorAtStart: state.Factions.GetFavor("ghostline")));
        var simulation = new GameSimulation(
            new BotnetFormulas(balance),
            balance,
            () => 0.5,
            ActivityCatalog.Empty);

        simulation.Advance(state, TimeSpan.FromSeconds(1));

        Assert.Equal(1234m, state.Player.Money);
        Assert.Equal(10, state.Factions.GetFavor("ghostline"));
        Assert.True(state.Factions.GetReputation("ghostline") > 0);
        Assert.Equal(0.1, state.Player.Skills.GetExperience(SkillKind.Hacking), 6);
        Assert.Equal(0.1, state.Player.Skills.GetExperience(SkillKind.Strength), 6);
        Assert.Equal(0.5, state.Player.Skills.GetExperience(SkillKind.Charisma), 6);
        Assert.Equal(1, state.Activities.Current!.Elapsed.TotalSeconds);
    }

    [Fact]
    public void Advance_Work_ReputationAndSkillRequirementsPromoteThePlayer()
    {
        var empty = System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty;
        var rankZero = new JobRankDefinition("Intern", 1, 100_000, 0, System.Collections.Immutable.ImmutableDictionary<SkillKind, int>.Empty, empty, System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1));
        var rankOne = new JobRankDefinition("Developer", 2, 1, 1, System.Collections.Immutable.ImmutableDictionary<SkillKind, int>.Empty, empty, System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1));
        var career = new CareerDefinition("software", [rankZero, rankOne]);
        var catalog = new ActivityCatalog([], [], [new CompanyDefinition("pixelworks", [career])], []);
        var state = new GameState(new Player(0), new Network(), DateTimeOffset.UnixEpoch);
        state.Activities.TryStart(new Activity(ActivityKind.Work, "pixelworks", ActivityMode.Focused, companyId: "pixelworks", careerId: "software"));
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()), new BalanceConfig(), () => 0.5, catalog);

        simulation.Advance(state, TimeSpan.FromSeconds(1));

        Assert.Equal(1, state.Activities.Current!.RankIndex);
        Assert.Equal(1, state.Employment.GetJob("pixelworks")!.Value.Rank);
    }
}
