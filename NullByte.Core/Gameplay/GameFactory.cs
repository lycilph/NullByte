using System.Security.Cryptography;
using System.Collections.Immutable;
using System.Text;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Gameplay;

/// <summary>Creates a new game session from the validated initial network supplied by Infrastructure.</summary>
public sealed class GameFactory : IGameFactory
{
    private readonly IInitialNetworkProvider networkProvider;
    private readonly BalanceConfig balance;
    private readonly IRandomSource? randomSource;
    private readonly GameRuntimeOptions runtimeOptions;
    private readonly IActivityCatalogProvider? activityCatalogProvider;

    /// <summary>
    /// Creates a factory whose games each own a seeded random sequence that is saved with the
    /// game, so loading a save continues the sequence instead of re-rolling outcomes.
    /// </summary>
    public GameFactory(IInitialNetworkProvider networkProvider)
        : this(networkProvider, new BalanceConfig())
    {
    }

    public GameFactory(IInitialNetworkProvider networkProvider, GameRuntimeOptions runtimeOptions)
        : this(networkProvider, new BalanceConfig(), runtimeOptions: runtimeOptions)
    {
        ArgumentNullException.ThrowIfNull(runtimeOptions);
    }

    public GameFactory(IInitialNetworkProvider networkProvider, GameRuntimeOptions runtimeOptions, IActivityCatalogProvider activityCatalogProvider)
        : this(networkProvider, new BalanceConfig(), runtimeOptions: runtimeOptions, activityCatalogProvider: activityCatalogProvider)
    { ArgumentNullException.ThrowIfNull(runtimeOptions); ArgumentNullException.ThrowIfNull(activityCatalogProvider); }

    /// <param name="randomSource">
    /// A source shared by every game this factory creates, for deterministic tests. When omitted,
    /// each game gets its own seeded sequence that is saved and restored with the game. A supplied
    /// source is saved only if it implements <see cref="IPersistentRandomSource"/>.
    /// </param>
    /// <param name="runtimeOptions">
    /// Runtime settings shared by every game this factory creates, including the
    /// <see cref="TimeProvider"/> that also stamps new games with their creation time.
    /// </param>
    public GameFactory(
        IInitialNetworkProvider networkProvider,
        BalanceConfig balance,
        IRandomSource? randomSource = null,
        GameRuntimeOptions? runtimeOptions = null,
        IActivityCatalogProvider? activityCatalogProvider = null)
    {
        ArgumentNullException.ThrowIfNull(networkProvider);
        ArgumentNullException.ThrowIfNull(balance);

        this.networkProvider = networkProvider;
        this.balance = balance;
        this.randomSource = randomSource;
        this.runtimeOptions = runtimeOptions ?? new GameRuntimeOptions();
        this.activityCatalogProvider = activityCatalogProvider;
    }

    public IGame CreateNewGame()
    {
        var definition = networkProvider.Load();
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Servers);
        ArgumentNullException.ThrowIfNull(definition.Connections);
        if (definition.Servers.Count(server => server.IsHomeServer) != 1)
            throw new InvalidOperationException("The initial network must define exactly one home server.");

        var network = new Network();
        foreach (var serverDefinition in definition.Servers)
        {
            network.AddServer(new Server(
                new ServerId(CreateStableServerId(serverDefinition.Hostname)),
                serverDefinition.Hostname,
                serverDefinition.StartingMoney,
                serverDefinition.MaximumMoney,
                serverDefinition.MinimumSecurity,
                serverDefinition.StartingSecurity,
                serverDefinition.RamGb,
                serverDefinition.HasRootAccess,
                serverDefinition.BaseDifficulty,
                serverDefinition.RequiredHackingLevel,
                serverDefinition.GrowthParameter));
        }

        foreach (var connection in definition.Connections)
        {
            var first = network.FindByHostname(connection.From)
                ?? throw new InvalidOperationException($"Connection source '{connection.From}' does not exist.");
            var second = network.FindByHostname(connection.To)
                ?? throw new InvalidOperationException($"Connection target '{connection.To}' does not exist.");
            network.Connect(first.Id, second.Id);
        }

        var homeDefinition = definition.Servers.Single(server => server.IsHomeServer);
        var homeServer = network.FindByHostname(homeDefinition.Hostname)
            ?? throw new InvalidOperationException("The configured home server does not exist in the network.");
        var state = new GameState(new Player(1000, homeServer.Id), network, runtimeOptions.TimeProvider.GetUtcNow());
        return CreateGame(state);
    }

    public IGame CreateRestoredGame(RestoredGameState restoredGame)
    {
        ArgumentNullException.ThrowIfNull(restoredGame);
        return CreateGame(restoredGame.State, restoredGame.Clock, restoredGame.RandomState);
    }

    private IGame CreateGame(
        GameState state,
        GameClockRestoreState? clockRestoreState = null,
        ulong? randomState = null)
    {
        var random = randomSource ?? (randomState is { } saved
            ? new SeededRandomSource(saved)
            : SeededRandomSource.CreateUnseeded());

        var botnetFormulas = new BotnetFormulas(balance);
        var activityCatalog = activityCatalogProvider is null ? ActivityCatalog.Default : MapActivityCatalog(activityCatalogProvider.Load());
        var activityFormulas = new ActivityFormulas(balance, new SkillFormulas(balance));
        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetPlayerProfileQueryHandler());
        queryHandlers.Register(new GetNetworkOverviewQueryHandler());
        queryHandlers.Register(new GetServerDetailsQueryHandler());
        queryHandlers.Register(new GetDirectoryListingQueryHandler());
        queryHandlers.Register(new GetFileContentQueryHandler());
        queryHandlers.Register(new GetBotnetConfigurationQueryHandler(balance));
        queryHandlers.Register(new GetBotnetStateQueryHandler(botnetFormulas));
        queryHandlers.Register(new GetActivityConfigurationQueryHandler(activityCatalog, activityFormulas));
        queryHandlers.Register(new GetActivityStateQueryHandler());

        var handlers = new CommandHandlerRegistry();
        var skills = new SkillFormulas(balance);
        var formulas = new ServerOperationFormulas(balance, skills);
        var mechanics = new ServerActionMechanics(formulas, random.NextDouble);
        handlers.Register(new HackCommandHandler(formulas, mechanics));
        handlers.Register(new ScanCommandHandler());
        handlers.Register(new AnalyzeCommandHandler(formulas));
        handlers.Register(new ConnectCommandHandler());
        handlers.Register(new HomeCommandHandler());
        handlers.Register(new CancelOperationCommandHandler());
        handlers.Register(new CancelOwnedOperationsCommandHandler());
        handlers.Register(new FileOperationCommandHandler());
        handlers.Register(new EditorFileCommandHandler());
        handlers.Register(new PurchaseBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register(new UpgradeBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register(new StartActivityCommandHandler(activityCatalog, skills, activityFormulas));
        handlers.Register(new StopActivityCommandHandler());
        handlers.Register(new SetActivityModeCommandHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            runtimeOptions,
            clockRestoreState: clockRestoreState,
            simulation: new NullByte.Domain.Simulation.GameSimulation(botnetFormulas, balance, random.NextDouble, activityCatalog),
            skillFormulas: skills,
            persistentRandom: random as IPersistentRandomSource,
            botnetFormulas: botnetFormulas,
            activityCatalog: activityCatalog,
            activityFormulas: activityFormulas,
            queryHandlers: queryHandlers);
    }

    internal static ActivityCatalog MapActivityCatalog(ActivityCatalogDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var courses = definition.Courses.Select(x => new CourseDefinition(x.Id, MapActivityKind(x.Kind), x.CostPerSecond, MapActivitySkills(x.ExperiencePerSecond))).ToImmutableArray();
        var facilities = definition.Facilities.Select(x => new FacilityDefinition(x.Id, MapActivityKind(x.Kind), x.ExperienceMultiplier, x.CostMultiplier)).ToImmutableArray();
        var companies = definition.Companies.Select(c => new CompanyDefinition(c.Id, c.Careers.Select(career => new CareerDefinition(career.Id, career.Ranks.Select(r => new JobRankDefinition(r.Title, r.SalaryPerSecond, r.ReputationPerSecond, r.RequiredReputation, MapActivityRequirements(r.RequiredLevels), MapActivitySkills(r.ExperiencePerSecond), MapActivitySkills(r.ReputationWeights)) { ReputationSkillFloor = r.ReputationSkillFloor }).ToImmutableArray())).ToImmutableArray())).ToImmutableArray();
        var crimes = definition.Crimes.Select(x => new CrimeDefinition(x.Id, x.DurationSeconds, x.Reward, x.Difficulty, MapActivitySkills(x.Experience), MapActivitySkills(x.SuccessWeights))).ToImmutableArray();
        return new ActivityCatalog(courses, facilities, companies, crimes);
    }

    private static SkillKind ParseSkill(string value) => Enum.TryParse<SkillKind>(value, true, out var skill) && Enum.IsDefined(skill) ? skill : throw new InvalidOperationException($"Unknown activity skill '{value}'.");
    private static ActivityKind MapActivityKind(string value) => value switch { "Study" => ActivityKind.Study, "Training" => ActivityKind.Training, "Work" => ActivityKind.Work, "Crime" => ActivityKind.Crime, _ => throw new InvalidOperationException($"Unknown activity kind '{value}'.") };
    private static ImmutableDictionary<SkillKind, double> MapActivitySkills(ImmutableDictionary<string, double> map) => map.ToImmutableDictionary(x => ParseSkill(x.Key), x => x.Value);
    private static ImmutableDictionary<SkillKind, int> MapActivityRequirements(ImmutableDictionary<string, int> map) => map.ToImmutableDictionary(x => ParseSkill(x.Key), x => x.Value);

    private static Guid CreateStableServerId(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hostname.Trim().ToLowerInvariant()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
