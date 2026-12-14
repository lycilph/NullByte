using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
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
    public async Task Write_WhenFileDoesNotExist_EmitsFileCreatedFact()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        var processor = new RecordingFactsProcessor();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<EditorFileCommand, EditorFileResult>(new EditorFileCommandHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new EditorFileCommand(EditorFileOperation.Write, "new.txt", "created"),
            Editor,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        var fact = Assert.IsType<NullByte.Domain.Facts.FileCreatedFact>(Assert.Single(processor.Facts));
        Assert.Equal(home.Id.Value, fact.ServerId);
        Assert.Equal("new.txt", fact.Path);
        Assert.Equal("new.txt", fact.Filename);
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

    [Fact]
    public async Task Write_WithDiscoveredTargetServer_WritesToThatServerWhileConnectedElsewhere()
    {
        var (game, home, other, _) = CreateCrossServerGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "/scripts/tool.cs",
                    "remote content",
                    TargetServerId: other.Id.Value),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(other.Id.ToString(), result.Value!.ServerId);
            Assert.Equal("scripts/tool.cs", result.Value.Path);

            var remoteFile = await game.QueryAsync(
                new GetFileContentQuery(other.Id.Value, "scripts/tool.cs"),
                TestContext.Current.CancellationToken);
            Assert.Equal("remote content", remoteFile?.Content);

            var homeFile = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "scripts/tool.cs"),
                TestContext.Current.CancellationToken);
            Assert.Equal("home content", homeFile?.Content);
        }
    }

    [Fact]
    public async Task Write_WithUndiscoveredTargetServer_ReturnsRejectedResult()
    {
        var (game, _, _, hidden) = CreateCrossServerGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "/secret.txt",
                    "must not be written",
                    TargetServerId: hidden.Id.Value),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("server-not-discovered", result.Code);
        }
    }

    [Fact]
    public async Task Write_WithTargetServerAndStaleTimestamp_ReturnsFileChangedConflict()
    {
        var (game, _, other, _) = CreateCrossServerGame();
        await using (game)
        {
            var before = await game.QueryAsync(
                new GetFileContentQuery(other.Id.Value, "scripts/tool.cs"),
                TestContext.Current.CancellationToken);
            Assert.NotNull(before);

            var external = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "/scripts/tool.cs",
                    "external update",
                    TargetServerId: other.Id.Value),
                Editor,
                TestContext.Current.CancellationToken);
            Assert.True(external.IsSuccess, external.Message);

            var stale = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "/scripts/tool.cs",
                    "stale content",
                    other.Id.ToString(),
                    before.Modified,
                    other.Id.Value),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(stale.IsSuccess);
            Assert.Equal("file-changed", stale.Code);
        }
    }


    [Fact]
    public async Task Write_WhenMustNotExistAndFileAlreadyExists_ReturnsRejectedResult()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "notes.txt", "must not overwrite", MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("file-already-exists", result.Code);
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "notes.txt"),
                TestContext.Current.CancellationToken);
            Assert.Equal("initial content", file?.Content);
        }
    }

    [Fact]
    public async Task Write_WhenMustNotExistAndFileIsMissing_CreatesFile()
    {
        var (game, home) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(EditorFileOperation.Write, "new.txt", "created", MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess, result.Message);
            var file = await game.QueryAsync(
                new GetFileContentQuery(home.Id.Value, "new.txt"),
                TestContext.Current.CancellationToken);
            Assert.Equal("created", file?.Content);
        }
    }

    [Fact]
    public async Task Write_WhenMustNotExistAndExpectedModifiedAtIsSpecified_ReturnsRejectedResult()
    {
        var (game, _) = CreateGame();
        await using (game)
        {
            var result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    "new.txt",
                    "content",
                    ExpectedModifiedAt: DateTimeOffset.UnixEpoch,
                    MustNotExist: true),
                Editor,
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("invalid-file-expectation", result.Code);
        }
    }

    private sealed class RecordingFactsProcessor : IFactsProcessor
    {
        public List<IGameFact> Facts { get; } = [];

        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context) =>
            Facts.AddRange(facts);
    }

    private static (Game Game, Server Home, Server Other, Server Hidden) CreateCrossServerGame()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var other = new Server(new ServerId(Guid.NewGuid()), "other", 0, 0, 1, 1, 8);
        var hidden = new Server(new ServerId(Guid.NewGuid()), "hidden", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(other);
        network.AddServer(hidden);
        var player = new Player(0, home.Id);
        player.DiscoverServer(other.Id);
        var state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "scripts/tool.cs", "home content");
        state.FileSystem.WriteFile(other.Id, "scripts/tool.cs", "original remote content");
        state.FileSystem.WriteFile(hidden.Id, "secret.txt", "secret");

        var handlers = new CommandHandlerRegistry();
        handlers.Register<EditorFileCommand, EditorFileResult>(new EditorFileCommandHandler());
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetFileContentQueryHandler());
        return (new Game(state, handlers, AllowAllActorPolicy.Instance, queryHandlers: queries, activityCatalog: ActivityCatalog.Empty), home, other, hidden);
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
