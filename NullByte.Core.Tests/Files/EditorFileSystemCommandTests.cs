using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Files;

public sealed class EditorFileSystemCommandTests
{
    private static readonly Actor Integration = new(ActorKind.Integration, "filesystem-test");

    [Fact]
    public async Task CreateDirectory_WhenPathIsValid_CreatesDirectoryOnDiscoveredServer()
    {
        var (game, state, home, remote) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(EditorFileSystemOperation.CreateDirectory, remote.Id.Value, "work/scripts"),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(remote.Id.ToString(), result.Value!.ServerId);
            Assert.True(state.FileSystem.DirectoryExists(remote.Id, "work/scripts"));
        }
    }

    [Fact]
    public async Task Delete_WhenFileExists_DeletesFile()
    {
        var (game, state, home, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(EditorFileSystemOperation.Delete, home.Id.Value, "notes.txt"),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.False(game.Current.State.FileSystem.TryReadFile(home.Id, "notes.txt", out _));
            Assert.False(result.Value!.IsDirectory);
        }
    }

    [Fact]
    public async Task Delete_WhenDirectoryIsNotEmptyAndNotRecursive_RejectsWithoutDeletingContents()
    {
        var (game, home, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(EditorFileSystemOperation.Delete, home.Id.Value, "scripts"),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("directory-not-empty", result.Code);
            Assert.True(game.Current.State.FileSystem.DirectoryExists(home.Id, "scripts"));
            Assert.True(game.Current.State.FileSystem.TryReadFile(home.Id, "scripts/main.cx", out _));
        }
    }

    [Fact]
    public async Task Delete_WhenDirectoryIsNotEmptyAndRecursive_DeletesDirectoryAndContents()
    {
        var (game, home, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(EditorFileSystemOperation.Delete, home.Id.Value, "scripts", Recursive: true),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.False(game.Current.State.FileSystem.DirectoryExists(home.Id, "scripts"));
            Assert.False(game.Current.State.FileSystem.TryReadFile(home.Id, "scripts/main.cx", out _));
            Assert.True(result.Value!.IsDirectory);
        }
    }

    [Fact]
    public async Task Move_WhenDestinationExists_RejectsWithoutOverwriting()
    {
        var (game, home, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(
                    EditorFileSystemOperation.Move,
                    home.Id.Value,
                    "notes.txt",
                    "existing.txt"),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("destination-already-exists", result.Code);
            Assert.True(game.Current.State.FileSystem.TryReadFile(home.Id, "notes.txt", out var source));
            Assert.Equal("initial content", source);
            Assert.True(game.Current.State.FileSystem.TryReadFile(home.Id, "existing.txt", out var destination));
            Assert.Equal("destination content", destination);
        }
    }

    [Fact]
    public async Task Move_WhenMovingDirectory_RetainsItsContentsAtDestination()
    {
        var (game, home, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileSystemCommand(
                    EditorFileSystemOperation.Move,
                    home.Id.Value,
                    "scripts",
                    "archive/scripts"),
                Integration,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.False(game.Current.State.FileSystem.DirectoryExists(home.Id, "scripts"));
            Assert.True(game.Current.State.FileSystem.TryReadFile(home.Id, "archive/scripts/main.cx", out var content));
            Assert.Equal("script content", content);
        }
    }

    private static (Game Game, GameState State, Server Home, Server Remote) CreateGame()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var remote = new Server(new ServerId(Guid.NewGuid()), "remote", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        var player = new Player(0, home.Id);
        player.DiscoverServer(remote.Id);
        var state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "notes.txt", "initial content");
        state.FileSystem.WriteFile(home.Id, "existing.txt", "destination content");
        state.FileSystem.WriteFile(home.Id, "scripts/main.cx", "script content");

        var handlers = new CommandHandlerRegistry();
        handlers.Register(new EditorFileSystemCommandHandler());
        return (
            new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty),
            state,
            home,
            remote);
    }
}
