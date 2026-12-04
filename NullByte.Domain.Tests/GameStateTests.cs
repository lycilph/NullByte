using NullByte.Domain.Networking;
using NullByte.Domain.Tests.Infrastructure;

namespace NullByte.Domain.Tests;

public sealed class GameStateTests
{
    [Fact]
    public void Constructor_ValidPlayerAndNetwork_ExposesOwnedStateAndCreationTime()
    {
        var player = DomainFactory.CreatePlayer();
        var network = new Network();
        var createdAt = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

        var gameState = new GameState(player, network, createdAt);

        Assert.Same(player, gameState.Player);
        Assert.Same(network, gameState.Network);
        Assert.Equal(createdAt, gameState.CreatedAt);
    }
}
