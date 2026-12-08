using System.Security.Cryptography;
using System.Text;
using NullByte.Core.GameRuntime;
using NullByte.Core.Files;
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
    private readonly IRandomSource randomSource;

    public GameFactory(IInitialNetworkProvider networkProvider)
        : this(networkProvider, new BalanceConfig(), new SystemRandomSource())
    {
    }

    public GameFactory(IInitialNetworkProvider networkProvider, BalanceConfig balance, IRandomSource randomSource)
    {
        ArgumentNullException.ThrowIfNull(networkProvider);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(randomSource);
        this.networkProvider = networkProvider;
        this.balance = balance;
        this.randomSource = randomSource;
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
        var state = new GameState(new Player(0, homeServer.Id), network, DateTimeOffset.UtcNow);
        return CreateGame(state);
    }

    public IGame CreateRestoredGame(RestoredGameState restoredGame)
    {
        ArgumentNullException.ThrowIfNull(restoredGame);
        return CreateGame(restoredGame.State, restoredGame.Clock);
    }

    private IGame CreateGame(GameState state, GameClockRestoreState? clockRestoreState = null)
    {
        var handlers = new CommandHandlerRegistry();
        var skills = new SkillFormulas(balance);
        var formulas = new ServerOperationFormulas(balance, skills);
        var mechanics = new ServerActionMechanics(formulas, randomSource.NextDouble);
        handlers.Register(new HackCommandHandler(formulas, mechanics));
        handlers.Register(new ScanCommandHandler());
        handlers.Register(new AnalyzeCommandHandler(formulas));
        handlers.Register(new ConnectCommandHandler());
        handlers.Register(new HomeCommandHandler());
        handlers.Register(new CancelOperationCommandHandler());
        handlers.Register(new CancelOwnedOperationsCommandHandler());
        handlers.Register(new FileOperationCommandHandler());
        handlers.Register(new EditorFileCommandHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            clockRestoreState: clockRestoreState,
            skillFormulas: skills);
    }

    private static Guid CreateStableServerId(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hostname.Trim().ToLowerInvariant()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
