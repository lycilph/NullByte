using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Infrastructure;

internal static class GameRuntimeTestFactory
{
    public static GameState CreateState(decimal playerMoney = 0) =>
        new(new Player(playerMoney), new Network(), DateTimeOffset.UtcNow);
}
