using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Files;

public sealed class EditorDirectoryCommandTests
{
    [Fact]
    public async Task List_WhenDirectoryExists_ReturnsEntriesForDiscoveredServer()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "scripts/main.cs", "content");

        var handlers = new CommandHandlerRegistry();
        handlers.Register(new EditorDirectoryCommandHandler());
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new EditorDirectoryCommand(home.Id.Value, "scripts"),
            new Actor(ActorKind.Integration, "test-session"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("scripts", result.Value!.Directory);
        var entry = Assert.Single(result.Value.Entries);
        Assert.Equal("main.cs", entry.Name);
        Assert.False(entry.IsDirectory);
    }

    [Fact]
    public async Task List_WhenServerIsNotDiscovered_ReturnsRejectedResult()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var remote = new Server(new ServerId(Guid.NewGuid()), "remote", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);

        var handlers = new CommandHandlerRegistry();
        handlers.Register(new EditorDirectoryCommandHandler());
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new EditorDirectoryCommand(remote.Id.Value, string.Empty),
            new Actor(ActorKind.Integration, "test-session"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("server-not-discovered", result.Code);
    }
}
