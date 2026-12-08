using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Files;

public sealed class EditorFileCommandTests
{
    private static readonly Actor Editor = new(ActorKind.Ui, string.Empty);

    [Fact]
    public async Task Read_WhenFileExists_ReturnsContentAndResolvedServerPath()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Read, "notes.txt"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(home.Id.ToString(), result.Value!.ServerId);
            Assert.Equal(home.Hostname, result.Value.Hostname);
            Assert.Equal("notes.txt", result.Value.Path);
            Assert.Equal("initial content", result.Value.Content);
        }
    }

    [Fact]
    public async Task Write_WhenFileDoesNotExist_CreatesFileOnCurrentServer()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "scripts/new.cs", "Console.WriteLine(1);"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(home.Id.ToString(), result.Value!.ServerId);
            Assert.Equal("scripts/new.cs", result.Value.Path);
            Assert.Equal("Console.WriteLine(1);", result.Value.Content);

            var view = game.Current;
            Assert.Contains(view.Files, file =>
                file.Path == "scripts/new.cs" && file.Content == "Console.WriteLine(1);");
        }
    }

    [Fact]
    public async Task Read_WhenFileDoesNotExist_ReturnsRejectedResult()
    {
        var (game, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Read, "missing.txt"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(CommandResultStatus.Rejected, result.Status);
            Assert.Equal("file-not-found", result.Code);
        }
    }

    [Fact]
    public async Task Write_WhenFileChangedSinceItWasRead_ReturnsConflictAndPreservesExternalContent()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var read = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Read, "notes.txt"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(read.IsSuccess, read.Message);

            var externalWrite = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "notes.txt", "terminal update"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(externalWrite.IsSuccess, externalWrite.Message);

            var staleWrite = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "stale editor content",
                    home.Id.ToString(),
                    read.Value!.ModifiedAt),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(staleWrite.IsSuccess);
            Assert.Equal("file-changed", staleWrite.Code);
            Assert.Contains(game.Current.Files, file =>
                file.Path == "notes.txt" && file.Content == "terminal update");
        }
    }

    [Fact]
    public async Task Write_WhenExpectedFileWasDeleted_ReturnsConflict()
    {
        var (game, _) = CreateGame();
        await using (game)
        {
            var read = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Read, "notes.txt"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(read.IsSuccess, read.Message);

            var delete = await game.SubmitAsync(
                new FileOperationCommand(FileOperation.DeleteFile, "notes.txt"),
                Editor,
                TestContext.Current.CancellationToken);

            // The editor's version token must not permit recreating a deleted file.
            var staleWrite = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "stale editor content",
                    read.Value!.ServerId,
                    read.Value.ModifiedAt),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(staleWrite.IsSuccess);
            Assert.Equal("file-changed", staleWrite.Code);
        }
    }

    [Fact]
    public async Task Write_WhenPathIsDirectory_ReturnsRejectedResult()
    {
        var (game, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "folder", "content"),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("path-is-directory", result.Code);
        }
    }

    [Fact]
    public async Task Write_WhenExpectedServerIsNoLongerActive_ReturnsRejectedResult()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var otherServerId = Guid.NewGuid().ToString();
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "must not be written",
                    otherServerId),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("server-changed", result.Code);
            Assert.Contains(game.Current.Files, file =>
                file.Path == "notes.txt" && file.Content == "initial content");
        }
    }

    private static (Game Game, Server Home) CreateGame()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "notes.txt", "initial content");

        var handlers = new CommandHandlerRegistry();
        handlers.Register<EditorFileCommand, EditorFileResult>(new EditorFileCommandHandler());
        return (new Game(state, handlers, AllowAllActorPolicy.Instance), home);
    }
}
