using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameViewTests
{
    [Fact]
    public void Constructor_ValidSnapshot_ExposesImmutableProjection()
    {
        var server = new GameServerView(
            "server-1",
            "n00dles",
            500m,
            1_000m,
            1.2,
            1.0,
            4,
            true,
            ImmutableArray.Create("server-2"));

        var view = new GameView(250m, ImmutableArray.Create(server));

        Assert.Equal(250m, view.PlayerMoney);
        Assert.Single(view.Servers);
        Assert.Equal("n00dles", view.Servers[0].Hostname);
        Assert.Equal("server-2", view.Servers[0].ConnectedServerIds[0]);
        Assert.Empty(view.SkillLevels);
    }

    [Fact]
    public void Constructor_NegativePlayerMoney_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameView(-1m, ImmutableArray<GameServerView>.Empty));
    }

    [Fact]
    public void Constructor_DefaultServerArray_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new GameView(0m, default));
    }
}
