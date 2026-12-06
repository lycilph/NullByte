using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameFactoryTests
{
    [Fact]
    public async Task CreateNewGame_InitialNetworkDefinition_BuildsConnectedNetworkWithStableIds()
    {
        var definition = new InitialNetworkDefinition(
            [
                new InitialServerDefinition("home", 0, 0, 1, 1, 8, true),
                new InitialServerDefinition("target", 500, 1_000, 1, 1, 4, false)
            ],
            [new InitialConnectionDefinition("home", "target")]);
        var factory = new GameFactory(
            new StaticInitialNetworkProvider(definition),
            new HackConfiguration(TimeSpan.FromSeconds(1), 0.75, 0.1m, 0.1),
            new FixedRandomSource(0.5));

        await using var first = factory.CreateNewGame();
        await using var second = factory.CreateNewGame();

        Assert.Equal(2, first.Current.Servers.Length);
        var home = Assert.Single(first.Current.Servers, server => server.Hostname == "home");
        var target = Assert.Single(first.Current.Servers, server => server.Hostname == "target");
        Assert.Contains(target.Id, home.ConnectedServerIds);
        Assert.Equal(home.Id, Assert.Single(second.Current.Servers, server => server.Hostname == "home").Id);
        Assert.Equal(500m, target.Money);
    }

    private sealed class StaticInitialNetworkProvider(InitialNetworkDefinition definition)
        : IInitialNetworkProvider
    {
        public InitialNetworkDefinition Load() => definition;
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }
}
