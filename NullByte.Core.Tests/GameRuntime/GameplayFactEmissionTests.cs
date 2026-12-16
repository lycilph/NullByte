using System.Collections.Concurrent;
using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameplayFactEmissionTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task StatusInspectedCommand_EmitsProgressionFact()
    {
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<StatusInspectedCommand, bool>(new StatusInspectedCommandHandler());

        await using var game = new Game(
            CreateConnectedState(),
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new StatusInspectedCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.IsType<StatusInspectedFact>(Assert.Single(processor.Facts));
    }

    [Fact]
    public async Task ScanCommand_EmitsDiscoveryFactOnlyForNewlyDiscoveredServers()
    {
        var state = CreateConnectedState();
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<ScanCommand, ScanResult>(new ScanCommandHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var firstScan = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);
        var secondScan = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);

        Assert.True(firstScan.IsSuccess);
        Assert.True(secondScan.IsSuccess);
        var fact = Assert.IsType<ServersDiscoveredFact>(Assert.Single(processor.Facts));
        var discovered = Assert.Single(fact.Servers);
        Assert.Equal("target", discovered.Hostname);
        Assert.NotEqual(Guid.Empty, discovered.ServerId);
        Assert.Equal(GameFactIds.ServersDiscovered, fact.Id);
    }

    [Fact]
    public async Task ConnectCommand_EmitsFactAfterChangingCurrentServer()
    {
        var state = CreateConnectedState();
        var target = state.Network.FindByHostname("target")!;
        state.Player.DiscoverServer(target.Id);
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new ConnectCommand("target"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var fact = Assert.IsType<ServerConnectedFact>(Assert.Single(processor.Facts));
        Assert.Equal(target.Id.Value, fact.ServerId);
        Assert.Equal("target", fact.Hostname);
        Assert.Equal("home", fact.PreviousHostname);
    }

    [Fact]
    public async Task PlayerFacingFileRead_EmitsFactOnlyAfterSuccessfulRead()
    {
        var state = CreateConnectedState();
        var home = state.Network.FindByHostname("home")!;
        state.FileSystem.WriteFile(home.Id, "readme.txt", "hello");
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<FileOperationCommand, FileOperationResult>(new FileOperationCommandHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var missing = await game.SubmitAsync(
            new FileOperationCommand(FileOperationKind.Read, ["missing.txt"]),
            Terminal,
            TestContext.Current.CancellationToken);
        var read = await game.SubmitAsync(
            new FileOperationCommand(FileOperationKind.Read, ["readme.txt"]),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(missing.IsSuccess);
        Assert.Contains("File not found", missing.Value!.Output.Single(), StringComparison.Ordinal);
        Assert.True(read.IsSuccess);
        var fact = Assert.IsType<FileReadFact>(Assert.Single(processor.Facts));
        Assert.Equal(home.Id.Value, fact.ServerId);
        Assert.Equal("readme.txt", fact.Path);
    }

    [Fact]
    public async Task ServerFileWrite_EmitsFactOnlyWhenCreatingANewFile()
    {
        var state = CreateConnectedState();
        var home = state.Network.FindByHostname("home")!;
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<ServerFileCommand, ServerFileResult>(new ServerFileCommandHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var firstWrite = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Write, home.Id.Value, "notes.txt", "first"),
            Terminal,
            TestContext.Current.CancellationToken);
        var overwrite = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Write, home.Id.Value, "notes.txt", "second"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(firstWrite.IsSuccess);
        Assert.True(overwrite.IsSuccess);
        var fact = Assert.IsType<FileCreatedFact>(Assert.Single(processor.Facts));
        Assert.Equal(home.Id.Value, fact.ServerId);
        Assert.Equal("notes.txt", fact.Path);
    }

    [Fact]
    public async Task PurchaseBotnetNode_EmitsFactOnlyAfterSuccessfulPurchase()
    {
        var state = new GameState(new Player(10_000m), new Network(), DateTimeOffset.UtcNow);
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseBotnetNodeCommand, BotnetPurchaseResult>(
            new PurchaseBotnetNodeCommandHandler(new BotnetFormulas(new BalanceConfig())));

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new PurchaseBotnetNodeCommand(),
            new Actor(ActorKind.Ui, ""),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var fact = Assert.IsType<BotnetNodePurchasedFact>(Assert.Single(processor.Facts));
        Assert.Equal(0, fact.NodeIndex);
        Assert.Equal(result.Value!.Cost, fact.Cost);
    }

    [Fact]
    public async Task NukeCommand_EmitsRootAccessFactAfterSuccessfulRootGrant()
    {
        var server = new Server(
            ServerId.New(), "home", 0, 0, 1, 1, 8,
            hasRootAccess: false,
            baseDifficulty: 1,
            requiredHackingLevel: 1);
        var network = new Network();
        network.AddServer(server);
        var player = new Player(1000m, server.Id);
        player.AddProgram(NullByte.Domain.Progression.ProgramIds.Nuke);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        var programCatalog = CreateNukeCatalog();
        handlers.Register<NukeCommand, NukeResult>(
            new NukeCommandHandler(new SkillFormulas(new BalanceConfig()), programCatalog));

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(new NukeCommand(), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var fact = Assert.IsType<RootAccessGainedFact>(Assert.Single(processor.Facts));
        Assert.Equal(server.Id.Value, fact.ServerId);
        Assert.Equal("home", fact.Hostname);
    }

    [Fact]
    public async Task StartStudyActivity_EmitsActivityStartedFactOnlyAfterSuccessfulStart()
    {
        var balance = new BalanceConfig();
        var skills = new SkillFormulas(balance);
        var formulas = new ActivityFormulas(balance, skills);
        var course = new Course(
            "algorithms",
            ActivityKind.Study,
            0m,
            System.Collections.Immutable.ImmutableDictionary<SkillKind, double>.Empty);
        var facility = new Facility("rothman-university", ActivityKind.Study, 1, 1);
        var catalog = new ActivityCatalog([course], [facility], [], []);
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<StartActivityCommand, string>(
            new StartActivityCommandHandler(catalog, skills, formulas));

        await using var game = new Game(
            CreateConnectedState(),
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: catalog);

        var result = await game.SubmitAsync(
            new StartActivityCommand(ActivityArea.Study, "algorithms", "rothman-university"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var fact = Assert.IsType<ActivityStartedFact>(Assert.Single(processor.Facts));
        Assert.Equal(ActivityKind.Study, fact.Kind);
        Assert.Equal("algorithms", fact.DefinitionId);
        Assert.Equal("rothman-university", fact.FacilityId);
    }

    [Fact]
    public async Task ScriptStartedCommand_EmitsFactForSuccessfullyCreatedProcess()
    {
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<ScriptStartedCommand, bool>(new ScriptStartedCommandHandler());

        await using var game = new Game(
            CreateConnectedState(),
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new ScriptStartedCommand(42, "home", "worker.cs", 2, 3.2),
            new Actor(ActorKind.System, "script-service"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var fact = Assert.IsType<ScriptStartedFact>(Assert.Single(processor.Facts));
        Assert.Equal(42, fact.ProcessId);
        Assert.Equal("home", fact.Hostname);
        Assert.Equal("worker.cs", fact.Filename);
        Assert.Equal(2, fact.Threads);
        Assert.Equal(3.2, fact.RamCost);
    }

    private static ProgramCatalog CreateNukeCatalog() =>
        new(
            [new ProgramOffer("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"])],
            new GameplayProgressionCatalog(
                [new ProgressionCapability("action.nuke", "NUKE", "Gain root access.", false, null)],
                [],
                []));

    private static GameState CreateConnectedState()
    {
        var home = new Server(
            ServerId.New(), "home", 0, 0, 1, 1, 8,
            hasRootAccess: true,
            baseDifficulty: 1,
            requiredHackingLevel: 1);
        var target = new Server(
            ServerId.New(), "target", 0, 0, 1, 1, 8,
            baseDifficulty: 1,
            requiredHackingLevel: 1);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        network.Connect(home.Id, target.Id);
        return new GameState(new Player(1000, home.Id), network, DateTimeOffset.UtcNow);
    }

    private sealed class RecordingFactsProcessor : IFactsProcessor
    {
        public ConcurrentQueue<IGameFact> Facts { get; } = new();

        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
        {
            foreach (var fact in facts)
                Facts.Enqueue(fact);
        }
    }
}
