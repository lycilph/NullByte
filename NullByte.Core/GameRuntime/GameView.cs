using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Immutable snapshot of the latest published game state.
/// </summary>
public sealed record GameView
{
    public GameView(decimal playerMoney, ImmutableArray<GameServerView> servers)
    {
        if (playerMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(playerMoney));

        if (servers.IsDefault)
            throw new ArgumentException("The server collection must be initialized.", nameof(servers));

        PlayerMoney = playerMoney;
        Servers = servers;
    }

    public decimal PlayerMoney { get; }

    public ImmutableArray<GameServerView> Servers { get; }
}
