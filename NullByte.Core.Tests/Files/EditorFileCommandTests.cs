using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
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

            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "scripts/new.cs"),
                TestContext.Current.CancellationToken);

            Assert.NotNull(file);
            Assert.Equal("Console.WriteLine(1);", file.Content);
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
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "notes.txt"),
                TestContext.Current.CancellationToken);

            Assert.NotNull(file);
            Assert.Equal("terminal update", file.Content);
        }
    }

    [Fact]
    public async Task Write_WhenMustNotExistAndFileExists_ReturnsConflictAndPreservesContent()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "must not overwrite",
                    home.Id.ToString(),
                    MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("file-already-exists", result.Code);
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "notes.txt"),
                TestContext.Current.CancellationToken);
            Assert.NotNull(file);
            Assert.Equal("initial content", file.Content);
        }
    }

    [Fact]
    public async Task Write_WhenMustNotExistAndFileIsAbsent_CreatesFile()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "new.txt",
                    "new content",
                    home.Id.ToString(),
                    MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "new.txt"),
                TestContext.Current.CancellationToken);
            Assert.NotNull(file);
            Assert.Equal("new content", file.Content);
        }
    }

    [Fact]
    public async Task Write_WhenMustNotExistAndExpectedModifiedAtAreBothSet_ReturnsRejectedResult()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "invalid expectation",
                    home.Id.ToString(),
                    DateTimeOffset.UnixEpoch,
                    MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("invalid-file-expectation", result.Code);
        }
    }

    [Fact]
    public async Task Write_WhenPathIsDirectory_ReturnsRejectedResult()
    {
        var (game, _) = CreateGame(createFolder: true);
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
    public async Task Write_WhenPathResolvesToRoot_ReturnsRejectedResult()
    {
        var (game, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "..", string.Empty),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("invalid-file-path", result.Code);
        }
    }

    [Fact]
    public async Task Write_WhenExpectedServerMatchesActiveServer_AcceptsWrite()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "notes.txt",
                    "updated content",
                    home.Id.ToString()),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(home.Id.ToString(), result.Value!.ServerId);
            Assert.Contains('-', result.Value.ServerId);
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
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "notes.txt"),
                TestContext.Current.CancellationToken);

            Assert.NotNull(file);
            Assert.Equal("initial content", file.Content);
        }
    }

    private static (Game Game, Server Home) CreateGame(bool createFolder = false)
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "notes.txt", "initial content");
        if (createFolder)
            state.FileSystem.CreateDirectory(home.Id, "folder");

        var handlers = new CommandHandlerRegistry();
        handlers.Register<EditorFileCommand, EditorFileResult>(new EditorFileCommandHandler());
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetFileContentQueryHandler());
        return (new Game(state, handlers, AllowAllActorPolicy.Instance, queryHandlers: queries, activityCatalog: ActivityCatalog.Empty), home);
    }
}
