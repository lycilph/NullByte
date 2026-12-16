namespace NullByte.Core.Tests.GameRuntime;

public sealed class ActorTests
{
    [Theory]
    [InlineData(ActorKind.Terminal, "")]
    [InlineData(ActorKind.Ui, "")]
    [InlineData(ActorKind.Script, "script-1")]
    [InlineData(ActorKind.System, "system-1")]
    [InlineData(ActorKind.Integration, "vscode-session-1")]
    public void Constructor_ValidIdentity_CreatesActor(ActorKind kind, string id)
    {
        var actor = new Actor(kind, id);

        Assert.Equal(kind, actor.Kind);
        Assert.Equal(id, actor.Id);
        Assert.True(actor.IsValid);
    }

    [Theory]
    [InlineData(ActorKind.Terminal, "terminal-1")]
    [InlineData(ActorKind.Ui, "ui-1")]
    [InlineData(ActorKind.Script, "")]
    [InlineData(ActorKind.System, " ")]
    [InlineData(ActorKind.Integration, "")]
    [InlineData(ActorKind.Integration, " ")]
    public void Constructor_InvalidIdentity_Throws(ActorKind kind, string id)
    {
        Assert.Throws<ArgumentException>(() => new Actor(kind, id));
    }

    [Fact]
    public void DefaultActor_IsInvalid()
    {
        Assert.False(default(Actor).IsValid);
    }

    [Fact]
    public void Constructor_UnknownKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Actor((ActorKind)999, ""));
    }
}
