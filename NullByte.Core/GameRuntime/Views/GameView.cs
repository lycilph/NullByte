using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Immutable snapshot of the latest published game state.
/// </summary>
public sealed record GameView
{
    public GameView(decimal playerMoney, ImmutableArray<GameServerView> servers, ImmutableArray<GameOperationView> operations = default)
    {
        if (playerMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(playerMoney));

        if (servers.IsDefault)
            throw new ArgumentException("The server collection must be initialized.", nameof(servers));

        PlayerMoney = playerMoney;
        Servers = servers;
        Operations = operations.IsDefault ? [] : operations;
    }

    public decimal PlayerMoney { get; }

    public ImmutableArray<GameServerView> Servers { get; }

    public ImmutableArray<GameOperationView> Operations { get; }
}
