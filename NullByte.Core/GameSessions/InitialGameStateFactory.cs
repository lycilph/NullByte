using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.GameSessions;

/// <summary>
/// Creates the minimal initial runtime state for a new game.
/// </summary>
internal static class InitialGameStateFactory
{
    private const decimal StartingMoney = 1000m;
    private const string HomeHostname = "home";
    private const double HomeRamGb = 8;

    public static GameState Create(DateTimeOffset createdAt)
    {
        var network = new Network();
        network.AddServer(new Server(
            ServerId.New(),
            HomeHostname,
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: HomeRamGb,
            hasRootAccess: true));

        return new GameState(new Player(StartingMoney), network, createdAt);
    }
}
