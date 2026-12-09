using System.Security.Cryptography;
using System.Text;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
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
        GameRuntimeOptions? runtimeOptions = null)
    {
        ArgumentNullException.ThrowIfNull(networkProvider);
        ArgumentNullException.ThrowIfNull(balance);

        this.networkProvider = networkProvider;
        this.balance = balance;
        this.randomSource = randomSource;
        this.runtimeOptions = runtimeOptions ?? new GameRuntimeOptions();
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
        var state = new GameState(new Player(0, homeServer.Id), network, runtimeOptions.TimeProvider.GetUtcNow());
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

        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetPlayerProfileQueryHandler());
        queryHandlers.Register(new GetNetworkOverviewQueryHandler());
        queryHandlers.Register(new GetServerDetailsQueryHandler());
        queryHandlers.Register(new GetDirectoryListingQueryHandler());
        queryHandlers.Register(new GetFileContentQueryHandler());
        queryHandlers.Register(new GetBotnetConfigurationQueryHandler(balance));
        queryHandlers.Register(new GetBotnetStateQueryHandler(new BotnetFormulas(balance)));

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
        var botnetFormulas = new BotnetFormulas(balance);
        handlers.Register(new PurchaseBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register(new UpgradeBotnetNodeCommandHandler(botnetFormulas));

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            runtimeOptions,
            clockRestoreState: clockRestoreState,
            skillFormulas: skills,
            persistentRandom: random as IPersistentRandomSource,
            botnetFormulas: botnetFormulas,
            queryHandlers: queryHandlers);
    }

    private static Guid CreateStableServerId(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hostname.Trim().ToLowerInvariant()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
