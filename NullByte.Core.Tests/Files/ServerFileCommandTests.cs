using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Files;

public sealed class ServerFileCommandTests
{
    private static readonly Actor Script = new(ActorKind.Script, "test-script");

    [Fact]
    public async Task List_DiscoveredServer_ReturnsAllFilesRecursively()
    {
        var (game, home, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.List, remote.Id.Value, ""),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(["a.txt", "tools/b.txt"], result.Value!.Entries.ToArray());
        _ = home;
    }

    [Fact]
    public async Task Read_DiscoveredServer_ReturnsContent()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, remote.Id.Value, "tools/b.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("remote-payload", result.Value!.Content);
    }

    [Fact]
    public async Task Read_MissingFile_IsRejectedFileNotFound()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, remote.Id.Value, "missing.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("file-not-found", result.Code);
    }

    [Fact]
    public async Task Write_NewNestedFile_CreatesIt()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Write, remote.Id.Value, "deep/nested/new.txt", Content: "written"),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        var read = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, remote.Id.Value, "deep/nested/new.txt"),
            Script, TestContext.Current.CancellationToken);
        Assert.Equal("written", read.Value!.Content);
    }

    [Fact]
    public async Task Write_OntoDirectory_IsRejectedPathIsDirectory()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Write, remote.Id.Value, "tools", Content: "x"),
            Script, TestContext.Current.CancellationToken);

        Assert.Equal("path-is-directory", result.Code);
    }

    [Fact]
    public async Task Delete_ExistingFile_RemovesIt()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Delete, remote.Id.Value, "a.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        var read = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, remote.Id.Value, "a.txt"),
            Script, TestContext.Current.CancellationToken);
        Assert.Equal("file-not-found", read.Code);
    }

    [Fact]
    public async Task Move_ToNewPathWithDirectories_MovesFile()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Move, remote.Id.Value, "a.txt", DestinationPath: "moved/deep/a.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        var read = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, remote.Id.Value, "moved/deep/a.txt"),
            Script, TestContext.Current.CancellationToken);
        Assert.Equal("remote-a", read.Value!.Content);
    }

    [Fact]
    public async Task Move_OntoExistingFile_IsRejectedFileExists()
    {
        var (game, _, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Move, remote.Id.Value, "a.txt", DestinationPath: "tools/b.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.Equal("file-exists", result.Code);
    }

    [Fact]
    public async Task Copy_ToAnotherServer_PreservesPaths()
    {
        var (game, home, remote, _) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(
                ServerFileOperationKind.Copy, remote.Id.Value, "",
                DestinationServerId: home.Id.Value,
                Paths: System.Collections.Immutable.ImmutableArray.Create("tools/b.txt")),
            Script, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        var read = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, home.Id.Value, "tools/b.txt"),
            Script, TestContext.Current.CancellationToken);
        Assert.Equal("remote-payload", read.Value!.Content);
    }

    [Fact]
    public async Task Read_UndiscoveredServer_IsRejectedServerNotDiscovered()
    {
        var (game, _, _, secret) = CreateGame();
        await using var owned = game;

        var result = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.Read, secret.Id.Value, "a.txt"),
            Script, TestContext.Current.CancellationToken);

        Assert.Equal("server-not-discovered", result.Code);
    }

    private static (Game Game, Server Home, Server Remote, Server Secret) CreateGame()
    {
        var home = CreateServer("home");
        var remote = CreateServer("remote");
        var secret = CreateServer("secret");
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        network.AddServer(secret);
        network.Connect(home.Id, remote.Id);

        var player = new Player(0, home.Id);
        player.DiscoverServer(remote.Id);
        var state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "home.txt", "home-payload");
        state.FileSystem.WriteFile(remote.Id, "a.txt", "remote-a");
        state.FileSystem.WriteFile(remote.Id, "tools/b.txt", "remote-payload");
        state.FileSystem.WriteFile(secret.Id, "a.txt", "secret-a");

        var handlers = new CommandHandlerRegistry();
        handlers.Register<ServerFileCommand, ServerFileResult>(new ServerFileCommandHandler());
        var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
        return (game, home, remote, secret);
    }

    private static Server CreateServer(string hostname) =>
        new(new ServerId(Guid.NewGuid()), hostname, 0, 0, 1, 1, 8, hasRootAccess: true);
}
