using System.Security.Cryptography;
using System.Text;
using NullByte.Core.GameRuntime;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Persistence;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Creates a new game session from the validated initial network supplied by Infrastructure.
/// </summary>
public sealed class GameFactory : IGameFactory
{
    private readonly IInitialNetworkProvider networkProvider;
    private readonly HackConfiguration hackConfiguration;
    private readonly IRandomSource randomSource;

    public GameFactory(IInitialNetworkProvider networkProvider)
        : this(networkProvider, HackConfiguration.Default, new SystemRandomSource())
    {
    }

    public GameFactory(
        IInitialNetworkProvider networkProvider,
        HackConfiguration hackConfiguration,
        IRandomSource randomSource)
    {
        ArgumentNullException.ThrowIfNull(networkProvider);
        ArgumentNullException.ThrowIfNull(hackConfiguration);
        ArgumentNullException.ThrowIfNull(randomSource);

        this.networkProvider = networkProvider;
        this.hackConfiguration = hackConfiguration;
        this.randomSource = randomSource;
    }

    public IGame CreateNewGame()
    {
        var definition = networkProvider.Load();
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Servers);
        ArgumentNullException.ThrowIfNull(definition.Connections);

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
                serverDefinition.HasRootAccess));
        }

        foreach (var connection in definition.Connections)
        {
            var first = network.FindByHostname(connection.From)
                ?? throw new InvalidOperationException($"Connection source '{connection.From}' does not exist.");
            var second = network.FindByHostname(connection.To)
                ?? throw new InvalidOperationException($"Connection target '{connection.To}' does not exist.");
            network.Connect(first.Id, second.Id);
        }

        var state = new GameState(new Player(0), network, DateTimeOffset.UtcNow);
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
        handlers.Register<HackCommand, HackResult>(
            new HackCommandHandler(hackConfiguration, randomSource));
        handlers.Register<CancelOperationCommand, bool>(new CancelOperationCommandHandler());
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            clockRestoreState: clockRestoreState);
    }

    private static Guid CreateStableServerId(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hostname.Trim().ToLowerInvariant()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
