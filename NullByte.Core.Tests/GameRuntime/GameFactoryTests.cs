using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Conditions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Narrative;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;
using NullByte.Core.GameRuntime.Events;
using System.Text.Json;
using NullByte.Domain.Progression;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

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
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            runtimeOptions: null,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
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
        Assert.Contains(configuration.Study.Courses, x => x.Id == "computer-science");
        Assert.Contains(configuration.Crime, x => x.Id == "shoplift" && x.Name == "Shoplift");
        Assert.Contains(configuration.Study.Courses, x => x.Id == "computer-science" && x.Name == "Computer Science");
        Assert.Contains(configuration.Study.Facilities, x => x.Id == "rothman-university" && x.Name == "Rothman University");
        var company = Assert.Single(configuration.Work);
        Assert.Equal("Pixelworks", company.Name);
        Assert.Contains(company.Careers, x => x.Id == "software" && x.Name == "Software");
        Assert.Contains(company.Careers, x => x.Id == "security" && x.Name == "Security");
        Assert.Equal("Study", state.Kind);
        Assert.Equal("Focused", state.Mode);
    }

    [Theory]
    [InlineData(ActivityArea.Study, "computer-science", "rothman-university", null, "Hacking")]
    [InlineData(ActivityArea.Work, "pixelworks", null, "security", "Charisma")]
    [InlineData(ActivityArea.Crime, "deal-drugs", null, null, "Charisma")]
    public async Task GetActivityState_RunningActivity_ListsTheSkillsItTrains(
        ActivityArea area, string definitionId, string? facilityId, string? careerId, string expectedSkill)
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);
        var actor = new Actor(ActorKind.Ui, string.Empty);
        var start = await game.SubmitAsync(
            new StartActivityCommand(area, definitionId, facilityId, careerId), actor, TestContext.Current.CancellationToken);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var state = await queries.QueryAsync(new GetActivityStateQuery(), TestContext.Current.CancellationToken);

        Assert.True(start.IsSuccess);
        Assert.Equal([expectedSkill], state.AffectedSkills);
    }

    [Fact]
    public async Task GetActivityState_NoActivity_ListsNoSkills()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var state = await queries.QueryAsync(new GetActivityStateQuery(), TestContext.Current.CancellationToken);

        Assert.True(state.AffectedSkills.IsDefault);
    }

    [Fact]
    public async Task StartActivity_Work_PublishesConfigurationChangedEventAndLiveReputation()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);
        var changed = new TaskCompletionSource<ActivityConfigurationChangedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Events.Subscribe(new ConfigurationChangedObserver(changed));

        var result = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Work, "pixelworks", CareerId: "software"),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var published = await changed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(published.Sequence > 0);
        Assert.Equal(0d, game.Current.Activity?.Reputation);
    }

    [Fact]
    public async Task StartStudy_FreeCourseAtSummitUniversity_IsRejected()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);

        var result = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Study, "computer-science", "summit-university"),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.Equal("activity-definition-not-found", result.Code);
    }

    [Fact]
    public async Task StartStudy_WithAuthoredBalanceProvider_UsesLoadedConfiguration()
    {
        var balanceProvider = new StaticBalanceConfigProvider(new BalanceConfig { ClassCostMultiplier = 100 });
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            balanceProvider,
            TestActivityCatalogProvider.Instance,
            runtimeOptions: null,
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        Assert.Equal(1, balanceProvider.LoadCount);
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);

        var result = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Study, "algorithms", "rothman-university"),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.Equal("insufficient-funds", result.Code);
        Assert.Equal(1, balanceProvider.LoadCount);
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

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0").State;

        Assert.Equal(ActivityMode.Background, restored.Activities.Current!.Mode);
        Assert.Equal(TimeSpan.FromSeconds(12), restored.Activities.Current.Elapsed);
        Assert.Equal(-40, restored.Activities.Current.MoneyEarned);
        Assert.Equal(23, restored.Employment.GetReputation("pixelworks"));
        Assert.Equal("software", restored.Employment.GetJob("pixelworks")!.Value.Career);
    }

    [Fact]
    public void Restorer_FreeCourseAtSummitUniversity_RejectsInvalidSavedActivity()
    {
        var snapshot = new GameSaveSnapshot(DateTimeOffset.UnixEpoch, 500m, TimeSpan.Zero, TimeSpan.Zero, 0, 1, [], [], "nullbyte.default", "1.0.0")
        {
            Activity = new GameSaveActivitySnapshot("Study", "computer-science", "summit-university", null, null, 0, true, "Focused", 0, 0, 0, 0, 0, 0, 0)
        };

        Assert.Throws<GameSaveRestoreException>(() =>
            new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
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
            skillFormulas: formulas, activityCatalog: ActivityCatalog.Empty);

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
        var factory = new GameFactory(new StaticInitialNetworkProvider(definition),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance);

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
        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0");
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), new BalanceConfig(), TestActivityCatalogProvider.Instance);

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
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), new BalanceConfig(), TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateNewGame();

        var snapshot = await CaptureAsync(game);
        Assert.NotNull(snapshot.RandomState);
    }

    [Fact]
    public async Task CreateRestoredGame_WithRandomState_ContinuesFromTheSavedSequencePosition()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()), new BalanceConfig(), TestActivityCatalogProvider.Instance);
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
        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0");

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

    [Fact]
    public async Task CreateNewGame_MatchingGameplayFact_CompletesMilestoneAndPublishesEvent()
    {
        var progression = new GameplayProgressionCatalog(
            [new ProgressionCapability("network.scan", "Network scan", "Scan nearby servers.", true, null)],
            [],
            [
                new ProgressionMilestone(
                    "tutorial.scan",
                    "First scan",
                    "Discover a neighboring server.",
                    GameFactIds.ServersDiscovered,
                    [new FactPayloadFilter(
                        "hostnames",
                        FactPayloadFilterOperator.Contains,
                        JsonSerializer.SerializeToElement("target"))],
                    ["network.scan"])
            ]);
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
            programCatalogProvider: new StaticProgramCatalogProvider(new ProgramCatalog([], progression)));
        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);
        var observer = new MilestoneEventObserver();
        using var subscription = game.Events.Subscribe(observer);

        var result = await game.SubmitAsync(
            new ScanCommand(),
            new Actor(ActorKind.Terminal, string.Empty),
            TestContext.Current.CancellationToken);
        var completedEvent = await observer.Received.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("tutorial.scan", completedEvent.MilestoneId);
        Assert.Equal(["tutorial.scan"], game.Current.CompletedMilestoneIds);
        Assert.Equal("Tutorial", game.Current.ProgressionMode);
    }

    [Fact]
    public async Task CreateNewGame_WithFreeplayMode_PersistsFreeplayWithoutTutorialMilestones()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance);

        await using var game = factory.CreateNewGame(ProgressionMode.Freeplay);
        var snapshot = await CaptureAsync(game);

        Assert.Equal("Freeplay", snapshot.ProgressionMode);
        Assert.Empty(snapshot.CompletedMilestoneIds);
    }

    [Fact]
    public async Task CreateNewGame_UsesConfiguredDefaultModeWhenNoModeIsSpecified()
    {
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            newGameMode: ProgressionMode.Freeplay);

        await using var game = factory.CreateNewGame();
        var snapshot = await CaptureAsync(game);

        Assert.Equal("Freeplay", snapshot.ProgressionMode);
    }

    [Fact]
    public async Task CreateNewGame_WithProgressionCatalogProvider_RetainsAuthoredDefinitions()
    {
        var expected = new GameplayProgressionCatalog(
            [new ProgressionCapability("network.scan", "Network scan", "Scan nearby servers.", true, null)],
            [],
            []);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: new StaticProgramCatalogProvider(new ProgramCatalog([], expected)));

        await using var game = Assert.IsType<Game>(factory.CreateNewGame());

        Assert.Same(expected, game.ProgressionCatalog);
    }

    [Fact]
    public async Task CreateNewGame_WithNarrativeCatalogProvider_RetainsAuthoredCatalog()
    {
        var expected = new NarrativeCatalog(
            [
                new NarrativeEvent(
                    "event.test",
                    "initialization",
                    "network",
                    GameFactIds.HackCompleted,
                    null,
                    "Hack completed.",
                    NarrativeDeliveryScope.Run,
                    [],
                    null)
            ],
            [],
            []);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StaticNarrativeCatalogProvider(expected));

        await using var game = Assert.IsType<Game>(factory.CreateNewGame());

        Assert.Same(expected, game.NarrativeCatalog);
    }

    [Fact]
    public async Task CreateNewGame_SeedsAuthoredDiscoveryFilesOnConfiguredServer()
    {
        var definition = new InitialNetworkDefinition(
            [
                new InitialServerDefinition("home", 0, 0, 1, 1, 8, true) { IsHomeServer = true },
                new InitialServerDefinition("target", 500, 1_000, 1, 1, 4, false)
            ],
            [new InitialConnectionDefinition("home", "target")]);
        var catalog = new NarrativeCatalog(
            [],
            [new NarrativeDiscovery(
                "discovery.profile",
                "target",
                "etc/profile.txt",
                false,
                "A profile was recovered.",
                "profile-content")],
            []);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(definition),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            programCatalogProvider: TestProgramCatalogProvider.Instance,
            narrativeCatalogProvider: new StaticNarrativeCatalogProvider(catalog));

        await using var game = factory.CreateNewGame();
        game.Clock.SetSpeedMultiplier(0);

        var scan = await game.SubmitAsync(
            new ScanCommand(),
            new Actor(ActorKind.Terminal, string.Empty),
            TestContext.Current.CancellationToken);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);
        var network = await queries.QueryAsync(
            new GetNetworkOverviewQuery(),
            TestContext.Current.CancellationToken);
        var target = Assert.Single(network.DiscoveredServers, server => server.Hostname == "target");
        var file = await queries.QueryAsync(
            new GetFileContentQuery(target.Id, "etc/profile.txt"),
            TestContext.Current.CancellationToken);

        Assert.True(scan.IsSuccess);
        Assert.Equal("profile-content", file?.Content);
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
        var factory = new GameFactory(new StaticInitialNetworkProvider(definition),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance);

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
        Assert.Equal("Tutorial", snapshot.ProgressionMode);
        Assert.NotEqual(Guid.Empty, snapshot.ProgressionRunId);
        Assert.Empty(snapshot.CompletedMilestoneIds);
    }

    [Fact]
    public async Task CreateNewGame_WithRuntimeOptions_UsesTheTimeProviderForCreationTime()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(HomeOnlyNetwork()),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            runtimeOptions: new GameRuntimeOptions(timeProvider: new FixedClockTimeProvider(fixedNow)));

        await using var game = factory.CreateNewGame();

        var snapshot = await Assert.IsType<IGameSaveSnapshotSource>(game, exactMatch: false)
            .CaptureSaveSnapshotAsync(TestContentIdentity.Id, TestContentIdentity.Version, TestContext.Current.CancellationToken);
        Assert.Equal(fixedNow, snapshot.GameCreatedAt);
    }

    private sealed class ConfigurationChangedObserver(TaskCompletionSource<ActivityConfigurationChangedEvent> changed)
        : IObserver<GameEvent>
    {
        public void OnNext(GameEvent value)
        {
            if (value is ActivityConfigurationChangedEvent configurationChanged) changed.TrySetResult(configurationChanged);
        }

        public void OnError(Exception error) => changed.TrySetException(error);

        public void OnCompleted()
        {
        }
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

    private sealed class StaticBalanceConfigProvider(BalanceConfig balance) : IBalanceConfigProvider
    {
        public int LoadCount { get; private set; }

        public BalanceConfigDefinition Load()
        {
            LoadCount++;
            var values = typeof(BalanceConfig).GetProperties()
                .ToImmutableDictionary(
                    property => property.Name,
                    property => Convert.ToDouble(property.GetValue(balance)),
                    StringComparer.OrdinalIgnoreCase);
            return new BalanceConfigDefinition(values);
        }
    }

    private sealed class StaticNarrativeCatalogProvider(NarrativeCatalog catalog) : INarrativeCatalogProvider
    {
        public NarrativeCatalog Load() => catalog;
    }

    private sealed class StaticProgramCatalogProvider(ProgramCatalog catalog) : IProgramCatalogProvider
    {
        public ProgramCatalog Load() => catalog;
    }

    private sealed class MilestoneEventObserver : IObserver<GameEvent>
    {
        public TaskCompletionSource<MilestoneCompletedEvent> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
            if (value is MilestoneCompletedEvent completed)
                Received.TrySetResult(completed);
        }

        public void OnError(Exception error) => Received.TrySetException(error);

        public void OnCompleted() { }
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }
}
