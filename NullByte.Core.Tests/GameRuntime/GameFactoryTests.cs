using System.Collections.Immutable;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameFactoryTests
{
    [Fact]
    public async Task CreateNewGame_InitialNetworkDefinition_BuildsConnectedNetworkWithStableIds()
    {
        var definition = new InitialNetworkDefinition(
            [
                new InitialServerDefinition("home", 0, 0, 1, 1, 8, true) { IsHomeServer = true },
                new InitialServerDefinition("target", 500, 1_000, 1, 1, 4, false)
            ],
            [new InitialConnectionDefinition("home", "target")]);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(definition),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            new FixedRandomSource(0.5));

        await using var first = factory.CreateNewGame();
        await using var second = factory.CreateNewGame();

        var firstQueries = Assert.IsType<IGameQueries>(first, exactMatch: false);
        var secondQueries = Assert.IsType<IGameQueries>(second, exactMatch: false);
        var firstNetwork = await firstQueries.QueryAsync(
            new GetNetworkOverviewQuery(),
            TestContext.Current.CancellationToken);
        var secondNetwork = await secondQueries.QueryAsync(
            new GetNetworkOverviewQuery(),
            TestContext.Current.CancellationToken);
        var home = Assert.Single(firstNetwork.DiscoveredServers, server => server.Hostname == "home");
        Assert.Empty(home.ConnectedDiscoveredServerIds);
        Assert.Equal(home.Id, Assert.Single(secondNetwork.DiscoveredServers, server => server.Hostname == "home").Id);

        var profile = await firstQueries.QueryAsync(
            new GetPlayerProfileQuery(),
            TestContext.Current.CancellationToken);
        Assert.Equal(home.Id, profile.HomeServerId);
        Assert.Equal(home.Id, profile.CurrentServerId);
        Assert.Equal(new[] { home.Id }, profile.DiscoveredServerIds);
    }

    [Fact]
    public async Task ActivityCommands_EnforceOneActiveActivityAndExposeConfiguration()
    {
        var factory = new GameFactory(new StaticInitialNetworkProvider(HomeOnlyNetwork()), TestActivityCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);
        var actor = new Actor(ActorKind.Ui, string.Empty);
        var start = await game.SubmitAsync(new StartActivityCommand(ActivityArea.Study, "computer-science", "rothman-university"), actor, TestContext.Current.CancellationToken);
        var duplicate = await game.SubmitAsync(new StartActivityCommand(ActivityArea.Crime, "shoplift"), actor, TestContext.Current.CancellationToken);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);
        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery(), TestContext.Current.CancellationToken);
        var state = await queries.QueryAsync(new GetActivityStateQuery(), TestContext.Current.CancellationToken);

        Assert.True(start.IsSuccess);
        Assert.Equal("activity-already-running", duplicate.Code);
        var company = Assert.Single(configuration.Work);
        Assert.Equal("pixelworks", company.Id);
        Assert.Equal("Pixelworks", company.Name);
        Assert.Equal(["software", "security"], company.Careers.Select(x => x.Id));
        Assert.All(company.Careers, career =>
        {
            Assert.False(career.IsEmployed);
            Assert.Equal("Entry level", career.RankTitle);
            Assert.Null(career.NextRankReputation);
        });
        var facility = Assert.Single(configuration.Study.Facilities);
        Assert.Equal("rothman-university", facility.Id);
        Assert.Equal("Rothman University", facility.Name);
        var course = Assert.Single(configuration.Study.Courses, x => x.Id == "computer-science");
        Assert.Equal("Computer Science", course.Name);
        Assert.Equal(0m, Assert.Single(course.Offers).CostPerSecond);
        Assert.Empty(configuration.Training.Courses);
        var shoplift = Assert.Single(configuration.Crime, x => x.Id == "shoplift");
        Assert.Equal("Shoplift", shoplift.Name);
        Assert.Equal(5, shoplift.DurationSeconds);
        Assert.Equal("Computer Science at Rothman University", state.DisplayName);
        Assert.Equal("Study", state.Kind);
        Assert.Equal("Focused", state.Mode);
    }

    [Fact]
    public async Task StartStudy_WithNonDefaultClassCostMultiplier_UsesSimulationCostFormula()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig { ClassCostMultiplier = 100 },
            TestActivityCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);

        var result = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Study, "algorithms", "rothman-university"),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.Equal("insufficient-funds", result.Code);
    }

    [Fact]
    public async Task GetActivityConfigurationQuery_LockedRanksAndCompanies_AreHidden()
    {
        await using var game = CreateGame(new LadderCatalogProvider());
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery(), TestContext.Current.CancellationToken);

        var company = Assert.Single(configuration.Work);
        Assert.Equal("acme", company.Id);
        var career = Assert.Single(company.Careers);
        Assert.Equal("Intern", career.RankTitle);
        Assert.Equal(0, career.RankIndex);
        Assert.False(career.IsEmployed);
        Assert.Equal(100, career.NextRankReputation);
    }

    [Fact]
    public async Task GetActivityConfigurationQuery_Courses_ReportFacilityAdjustedOffers()
    {
        await using var game = CreateGame(new LadderCatalogProvider());
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery(), TestContext.Current.CancellationToken);

        var algorithms = Assert.Single(configuration.Study.Courses, x => x.Id == "algorithms");
        var summit = Assert.Single(algorithms.Offers, x => x.FacilityId == "summit-university");
        Assert.Equal(120m, summit.CostPerSecond);
        Assert.Equal(4, Assert.Single(summit.ExperiencePerSecond).Value);
        var free = Assert.Single(configuration.Study.Courses, x => x.Id == "computer-science");
        var freeAtSummit = Assert.Single(free.Offers, x => x.FacilityId == "summit-university");
        Assert.Equal(0m, freeAtSummit.CostPerSecond);
        Assert.Equal(0.5, Assert.Single(freeAtSummit.ExperiencePerSecond).Value);
    }

    [Fact]
    public async Task GetActivityStateQuery_WorkActivity_DescribesCompanyAndRank()
    {
        await using var game = CreateGame(TestActivityCatalogProvider.Instance);
        game.Clock.SetSpeedMultiplier(0);
        var actor = new Actor(ActorKind.Ui, string.Empty);
        var start = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Work, "pixelworks", CareerId: "software"),
            actor,
            TestContext.Current.CancellationToken);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var state = await queries.QueryAsync(new GetActivityStateQuery(), TestContext.Current.CancellationToken);
        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery(), TestContext.Current.CancellationToken);

        Assert.True(start.IsSuccess);
        Assert.Equal("Pixelworks, Entry level", state.DisplayName);
        Assert.True(Assert.Single(configuration.Work).Careers.Single(x => x.Id == "software").IsEmployed);
    }

    [Fact]
    public async Task GetSkillProgressQuery_NewGame_ReportsAscendingThresholdsForEverySkill()
    {
        await using var game = CreateGame(TestActivityCatalogProvider.Instance);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var progress = await queries.QueryAsync(new GetSkillProgressQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(Enum.GetValues<SkillKind>().Length, progress.Skills.Length);
        Assert.All(progress.Skills, skill =>
        {
            Assert.Equal(1, skill.Level);
            Assert.True(skill.ExperienceForNextLevel > skill.ExperienceAtLevel);
        });
    }

    [Fact]
    public void Restorer_ActiveActivityAndEmployment_PreservesProgressAndResumesInBackground()
    {
        var snapshot = new GameSaveSnapshot(DateTimeOffset.UnixEpoch, 500m, TimeSpan.Zero, TimeSpan.Zero, 0, 1, [], [], "nullbyte.default", "1.0.0")
        {
            Activity = new GameSaveActivitySnapshot("Study", "algorithms", "rothman-university", null, null, 0, true, "Focused", 0, TimeSpan.FromSeconds(12).Ticks, 0, -40, 8, 0, 0),
            CompanyReputation = ImmutableDictionary<string, double>.Empty.Add("pixelworks", 23),
            Employment = ImmutableDictionary<string, GameSaveEmploymentSnapshot>.Empty.Add("pixelworks", new("software", 0))
        };

        var restored = new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0").State;

        Assert.Equal(ActivityMode.Background, restored.Activities.Current!.Mode);
        Assert.Equal(TimeSpan.FromSeconds(12), restored.Activities.Current.Elapsed);
        Assert.Equal(-40, restored.Activities.Current.MoneyEarned);
        Assert.Equal(23, restored.Employment.GetReputation("pixelworks"));
        Assert.Equal("software", restored.Employment.GetJob("pixelworks")!.Value.Career);
    }

    [Fact]
    public async Task GameDynamicView_SkillExperience_ProjectsLevelsForEverySkill()
    {
        var network = new Network();
        var home = new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(home);
        var player = new Player(0, home.Id);
        player.Skills.AddExperience(SkillKind.Hacking, 10_000);
        player.Skills.AddExperience(SkillKind.Strength, 2_000);
        var balance = new BalanceConfig
        {
            HackingSkillMultiplier = 2,
            StrengthSkillMultiplier = 0.5
        };
        var formulas = new SkillFormulas(balance);
        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            skillFormulas: formulas);

        Assert.Equal(formulas.CalculateLevel(SkillKind.Hacking, 10_000), game.Current.SkillLevels["Hacking"]);
        Assert.Equal(formulas.CalculateLevel(SkillKind.Strength, 2_000), game.Current.SkillLevels["Strength"]);
        Assert.Equal(1, game.Current.SkillLevels["Defense"]);
        Assert.Equal(1, game.Current.SkillLevels["Dexterity"]);
        Assert.Equal(1, game.Current.SkillLevels["Agility"]);
        Assert.Equal(1, game.Current.SkillLevels["Charisma"]);
    }

    [Fact]
    public void CreateNewGame_InitialNetworkWithoutExactlyOneHomeServer_Throws()
    {
        var definition = new InitialNetworkDefinition(
            [new InitialServerDefinition("server", 0, 0, 1, 1, 8, true)],
            []);
        var factory = new GameFactory(new StaticInitialNetworkProvider(definition), TestActivityCatalogProvider.Instance);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateNewGame());

        Assert.Contains("exactly one home server", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateRestoredGame_RestoredState_CreatesRuntimeWithRestoredClock()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1234m,
            TimeSpan.FromMinutes(11),
            TimeSpan.FromMinutes(1),
            1440,
            0,
            [new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true)],
            [],
            "nullbyte.default",
            "1.0.0")
        {
            HomeServerId = homeId,
            CurrentServerId = homeId,
            DiscoveredServerIds = [homeId]
        };
        var restored = new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0");
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateRestoredGame(restored);

        Assert.Equal(1234m, game.Current.PlayerMoney);
        Assert.Equal(1, game.Current.DiscoveredServerCount);
        Assert.Equal(TimeSpan.FromMinutes(11), game.Clock.SimulationTime);
        Assert.Equal(TimeSpan.FromMinutes(1), game.Clock.AccumulatedTime);
        Assert.Equal(1440, game.Clock.SimulationTick);
        Assert.Equal(0, game.Clock.SpeedMultiplier);
    }

    [Fact]
    public async Task CreateNewGame_WithoutInjectedRandomSource_SavesItsRandomState()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateNewGame();

        var snapshot = await CaptureAsync(game);
        Assert.NotNull(snapshot.RandomState);
    }

    [Fact]
    public async Task CreateRestoredGame_WithRandomState_ContinuesFromTheSavedSequencePosition()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), TestActivityCatalogProvider.Instance);
        var snapshot = new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            0m,
            TimeSpan.Zero,
            TimeSpan.Zero,
            0,
            1,
            [],
            [],
            "nullbyte.default",
            "1.0.0",
            RandomState: 987654321UL);
        var restored = new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0");

        await using var game = factory.CreateRestoredGame(restored);

        Assert.Equal(987654321UL, (await CaptureAsync(game)).RandomState);
    }

    [Fact]
    public async Task CreateNewGame_WithInjectedNonPersistentRandomSource_SavesNoRandomState()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            new FixedRandomSource(0.5));

        await using var game = factory.CreateNewGame();

        Assert.Null((await CaptureAsync(game)).RandomState);
    }

    private static InitialNetworkDefinition HomeOnlyNetwork() =>
        new([new InitialServerDefinition("home", 0, 0, 1, 1, 8, true) { IsHomeServer = true }], []);

    private static Task<GameSaveSnapshot> CaptureAsync(IGame game) =>
        Assert.IsType<IGameSaveSnapshotSource>(game, exactMatch: false)
            .CaptureSaveSnapshotAsync(TestContentIdentity.Id, TestContentIdentity.Version, TestContext.Current.CancellationToken);

    [Fact]
    public async Task CaptureSaveSnapshot_UsesPublishedStateAndClockProgress()
    {
        var definition = new InitialNetworkDefinition(
            [
                new InitialServerDefinition("home", 0, 0, 1, 1, 8, true) { IsHomeServer = true },
                new InitialServerDefinition("target", 500, 1_000, 1, 1, 4, false)
            ],
            [new InitialConnectionDefinition("home", "target")]);
        var factory = new GameFactory(new StaticInitialNetworkProvider(definition), TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);

        var snapshot = await Assert.IsType<IGameSaveSnapshotSource>(game, exactMatch: false)
            .CaptureSaveSnapshotAsync(TestContentIdentity.Id, TestContentIdentity.Version, TestContext.Current.CancellationToken);

        Assert.Equal(1000m, snapshot.PlayerMoney);
        Assert.Equal(2, snapshot.Servers.Length);
        Assert.Equal(500m, Assert.Single(snapshot.Servers, server => server.Hostname == "target").Money);
        Assert.Single(snapshot.Connections);
        Assert.Equal("nullbyte.default", snapshot.ContentId);
        Assert.Equal("1.0.0", snapshot.ContentVersion);
        Assert.Equal(game.Clock.SimulationTime, snapshot.SimulationTime);
        Assert.Equal(game.Clock.AccumulatedTime, snapshot.AccumulatedTime);
        Assert.Equal(game.Clock.SimulationTick, snapshot.SimulationTick);
        Assert.Equal(0, snapshot.SpeedMultiplier);
    }

    [Fact]
    public async Task CreateNewGame_WithRuntimeOptions_UsesTheTimeProviderForCreationTime()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new GameRuntimeOptions(timeProvider: new FixedClockTimeProvider(fixedNow)),
            TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateNewGame();

        var snapshot = await Assert.IsType<IGameSaveSnapshotSource>(game, exactMatch: false)
            .CaptureSaveSnapshotAsync(TestContentIdentity.Id, TestContentIdentity.Version, TestContext.Current.CancellationToken);
        Assert.Equal(fixedNow, snapshot.GameCreatedAt);
    }

    private sealed class FixedClockTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class StaticInitialNetworkProvider(InitialNetworkDefinition definition)
        : IInitialNetworkProvider
    {
        public InitialNetworkDefinition Load() => definition;
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }

    private static IGame CreateGame(IActivityCatalogProvider catalogProvider) =>
        new GameFactory(new StaticInitialNetworkProvider(HomeOnlyNetwork()), catalogProvider).CreateNewGame();

    /// <summary>A two-rank career, a gated company and paid/free courses at two facilities.</summary>
    private sealed class LadderCatalogProvider : IActivityCatalogProvider
    {
        public ActivityCatalogDefinition Load()
        {
            var hacking = ImmutableDictionary<string, double>.Empty.Add("hacking", 1);
            var none = ImmutableDictionary<string, int>.Empty;
            return new ActivityCatalogDefinition(
                [
                    new("computer-science", "Study", 0, ImmutableDictionary<string, double>.Empty.Add("hacking", 0.5)),
                    new("algorithms", "Study", 40, ImmutableDictionary<string, double>.Empty.Add("hacking", 2))
                ],
                [
                    new("rothman-university", "Study", 1, 1),
                    new("summit-university", "Study", 2, 3)
                ],
                [
                    new("acme",
                    [
                        new("software",
                        [
                            new("Intern", 1, 0.1, 0, none, hacking, hacking, 0),
                            new("Developer", 4, 0.5, 100, none.Add("hacking", 5), hacking, hacking, 0)
                        ])
                    ]),
                    new("gatekeeper",
                    [
                        new("software", [new("Guarded", 1, 0.1, 0, none.Add("hacking", 50), hacking, hacking, 0)])
                    ])
                ],
                [new("shoplift", 5, 100, 1, hacking, hacking)]);
        }
    }
}
