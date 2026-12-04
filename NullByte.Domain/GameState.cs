using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain;

public sealed class GameState
{
    public GameState(Player player, Network network, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(network);

        Player = player;
        Network = network;
        CreatedAt = createdAt;
    }

    public Player Player { get; }

    public Network Network { get; }

    public DateTimeOffset CreatedAt { get; }
}
