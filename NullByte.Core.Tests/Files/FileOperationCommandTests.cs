using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Files;

public sealed class FileOperationCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task FileCommands_StateWithWorkingDirectory_PreserveLegacyPathAndOutputBehavior()
    {
        var (game, home, remote) = CreateGame();
        await using (game)
        {
            async Task<string[]> Run(FileOperationKind kind, params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(kind, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess, result.Message);
                return result.Value!.Output.ToArray();
            }

            Assert.Equal(new[] { "Created tools/net/ on home." }, await Run(FileOperationKind.MakeDirectory, "tools/net"));
            Assert.Equal(new[] { "net/", "a.txt" }, await Run(FileOperationKind.List, "tools"));
            Assert.Empty(await Run(FileOperationKind.ChangeDirectory, "tools"));
            Assert.Equal(new[] { "/tools" }, await Run(FileOperationKind.PrintWorkingDirectory));
            Assert.Equal(new[] { "payload" }, await Run(FileOperationKind.Read, "a.txt"));
            Assert.Equal(new[] { "Moved tools/a.txt to renamed.txt on home." }, await Run(FileOperationKind.Move, "a.txt", "../renamed.txt"));
            Assert.Equal(new[] { "Deleted tools/net/." }, await Run(FileOperationKind.RemoveDirectory, "net"));
            Assert.Equal(new[] { "Deleted renamed.txt." }, await Run(FileOperationKind.Remove, "../renamed.txt"));
        }
    }

    [Fact]
    public async Task CopyFiles_StateWithMultipleSources_CopiesFileContentsAndFullResolvedPaths()
    {
        var (game, home, remote) = CreateGame();
        await using (game)
        {
            async Task<FileOperationResult> Run(params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(FileOperationKind.Copy, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess);
                return result.Value!;
            }
            Assert.True((await game.SubmitAsync(new FileOperationCommand(FileOperationKind.ChangeDirectory, ImmutableArray.Create("tools")), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
            Assert.Equal(new[] { "Files tools/a.txt copied to remote" }, (await Run("a.txt", "remote")).Output);
            var snapshot = await game.CaptureSaveSnapshotAsync("nullbyte.default", "1.0.0", TestContext.Current.CancellationToken);
            Assert.Contains(snapshot.Files, file => file.ServerId == remote.Id.Value && file.Path == "tools/a.txt" && file.Content == "payload");
            Assert.Contains(snapshot.Directories, directory => directory.ServerId == home.Id.Value && directory.Path == "archive/empty");
            Assert.Equal("tools", snapshot.PlayerWorkingDirectory);
        }
    }

    [Fact]
    public async Task CopyFile_StateWithRelativePaths_CopiesFilePreservingSource()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            async Task<string[]> Run(FileOperationKind kind, params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(kind, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess, result.Message);
                return result.Value!.Output.ToArray();
            }

            Assert.Empty(await Run(FileOperationKind.ChangeDirectory, "tools"));
            Assert.Equal(new[] { "Copied tools/a.txt to archive/copy.txt on home." }, await Run(FileOperationKind.CopyFile, "a.txt", "../archive/copy.txt"));
            Assert.Equal(new[] { "payload" }, await Run(FileOperationKind.Read, "../archive/copy.txt"));
            Assert.Equal(new[] { "payload" }, await Run(FileOperationKind.Read, "a.txt"));
        }
    }

    [Fact]
    public async Task CopyFile_StateWithDirectoryDestination_CopiesIntoDirectoryKeepingName()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            async Task<string[]> Run(FileOperationKind kind, params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(kind, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess, result.Message);
                return result.Value!.Output.ToArray();
            }

            Assert.Equal(new[] { "Copied tools/a.txt to archive/a.txt on home." }, await Run(FileOperationKind.CopyFile, "tools/a.txt", "archive"));
            Assert.Equal(new[] { "payload" }, await Run(FileOperationKind.Read, "/archive/a.txt"));
            Assert.Equal(new[] { "Copied tools/a.txt to a.txt on home." }, await Run(FileOperationKind.CopyFile, "tools/a.txt", "/"));
            Assert.Equal(new[] { "payload" }, await Run(FileOperationKind.Read, "/a.txt"));
            Assert.Equal(new[] { "File already exists: archive/a.txt" }, await Run(FileOperationKind.CopyFile, "tools/a.txt", "archive"));
        }
    }

    [Fact]
    public async Task CopyFile_StateWithExistingDestinationFile_RejectsWithoutOverwriting()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            async Task<string[]> Run(FileOperationKind kind, params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(kind, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess, result.Message);
                return result.Value!.Output.ToArray();
            }

            Assert.Equal(new[] { "File already exists: other.txt" }, await Run(FileOperationKind.CopyFile, "tools/a.txt", "other.txt"));
            Assert.Equal(new[] { "other" }, await Run(FileOperationKind.Read, "other.txt"));
            Assert.Equal(new[] { "other.txt is a file, not a directory." }, await Run(FileOperationKind.CopyFile, "tools/a.txt", "other.txt/nested.txt"));
        }
    }

    [Fact]
    public async Task CopyFile_StateWithDirectoryOrMissingSource_RejectsWithoutCreatingDestination()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            async Task<string[]> Run(FileOperationKind kind, params string[] arguments)
            {
                var result = await game.SubmitAsync(new FileOperationCommand(kind, arguments.ToImmutableArray()), Terminal, TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess, result.Message);
                return result.Value!.Output.ToArray();
            }

            Assert.Equal(new[] { "tools is a directory; copy copies files only." }, await Run(FileOperationKind.CopyFile, "tools", "destination.txt"));
            Assert.Equal(new[] { "File not found: missing.txt" }, await Run(FileOperationKind.CopyFile, "missing.txt", "destination.txt"));
            Assert.Equal(new[] { "File not found: destination.txt" }, await Run(FileOperationKind.Read, "destination.txt"));
        }
    }

    [Fact]
    public async Task TerminalCommands_StateWithCopyAlias_CopiesFileAndRejectsWrongArgumentCount()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            using var dispatcher = new CommandDispatcher(game, CommandRegistryFactory.CreateDefault(new NoOpApplicationLifetime()));
            var output = System.Threading.Channels.Channel.CreateUnbounded<string>();
            dispatcher.OutputProduced += entry => output.Writer.TryWrite(entry.Text);

            var invalid = dispatcher.Dispatch("copy only-one-argument");
            Assert.Contains(invalid.Output, item => item.Text == "Usage: copy <source> <destination>");

            _ = dispatcher.Dispatch("cp tools/a.txt copied.txt");
            Assert.Equal("Copied tools/a.txt to copied.txt on home.", await output.Reader.ReadAsync(TestContext.Current.CancellationToken));

            _ = dispatcher.Dispatch("cat copied.txt");
            Assert.Equal("payload", await output.Reader.ReadAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task TerminalCommands_StateWithParsedArguments_PreserveUsageAndPathErrors()
    {
        var (game, _, _) = CreateGame();
        await using (game)
        {
            using var dispatcher = new CommandDispatcher(game, CommandRegistryFactory.CreateDefault(new NoOpApplicationLifetime()));
            var output = System.Threading.Channels.Channel.CreateUnbounded<string>();
            dispatcher.OutputProduced += entry => output.Writer.TryWrite(entry.Text);

            var invalid = dispatcher.Dispatch("mv only-one-argument");
            Assert.Contains(invalid.Output, item => item.Text == "Usage: mv <source> <destination>");

            _ = dispatcher.Dispatch("mkdir a//b");
            Assert.StartsWith("Path segments must be simple names", await output.Reader.ReadAsync(TestContext.Current.CancellationToken));

            _ = dispatcher.Dispatch("cd tools");
            _ = dispatcher.Dispatch("pwd");
            Assert.Equal("/tools", await output.Reader.ReadAsync(TestContext.Current.CancellationToken));

            _ = dispatcher.Dispatch("cat a.txt");
            Assert.Equal("payload", await output.Reader.ReadAsync(TestContext.Current.CancellationToken));
        }
    }

    private static (Game Game, Server Home, Server Remote) CreateGame()
    {
        var home = CreateServer("home");
        var remote = CreateServer("remote");
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "tools/a.txt", "payload");
        state.FileSystem.WriteFile(home.Id, "other.txt", "other");
        state.FileSystem.CreateDirectory(home.Id, "archive/empty");
        var handlers = new CommandHandlerRegistry();
        handlers.Register<FileOperationCommand, FileOperationResult>(new FileOperationCommandHandler());
        return (new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty), home, remote);
    }

    private static Server CreateServer(string hostname) =>
        new(new ServerId(Guid.NewGuid()), hostname, 0, 0, 1, 1, 8);

    private sealed class NoOpApplicationLifetime : IApplicationLifetime
    {
        public void RequestShutdown() { }
    }
}
