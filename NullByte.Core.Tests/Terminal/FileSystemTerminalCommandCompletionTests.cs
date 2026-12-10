using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Terminal;
using NullByte.Core.Terminal.Commands;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Terminal;

public sealed class FileSystemTerminalCommandCompletionTests
{
    [Fact]
    public async Task GetCompletions_ScpFirstArgument_SuggestsSourceFiles()
    {
        await using var game = CreateGame();
        var completer = CreateCompleter();

        var suggestions = await completer.GetCompletionsAsync(CreateContext(game, [], "tool", 0));

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/");
    }

    [Fact]
    public async Task GetCompletions_ScpLaterArgument_SuggestsSourceFilesAndDestinationServers()
    {
        await using var game = CreateGame();
        var completer = CreateCompleter();

        var suggestions = await completer.GetCompletionsAsync(
            CreateContext(game, ["tools/script.cs"], "", 1));

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/");
        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "remote-host");
    }

    [Fact]
    public async Task GetCompletions_ScpNestedSourceArgument_PreservesTypedDirectoryPrefix()
    {
        await using var game = CreateGame();
        var completer = CreateCompleter();

        var suggestions = await completer.GetCompletionsAsync(
            CreateContext(game, ["tools/script.cs"], "tools/", 1));

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/script.cs");
    }

    private static FileSystemTerminalCommand CreateCompleter() =>
        new("scp", "Copy files to another server.", "scp <file...> <hostname>", FileOperationKind.Copy);

    private static CompletionContext CreateContext(
        Game game,
        IReadOnlyList<string> arguments,
        string currentArgument,
        int argumentIndex) =>
        new(arguments, currentArgument, argumentIndex, game, null);

    private static Game CreateGame()
    {
        var homeId = new ServerId(Guid.NewGuid());
        var remoteId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));
        network.AddServer(new Server(remoteId, "remote-host", 0, 0, 1, 1, 8));
        network.Connect(homeId, remoteId);

        var player = new Player(0, homeId);
        player.DiscoverServer(remoteId);
        var fileSystem = new VirtualFileSystem();
        fileSystem.WriteFile(homeId, "tools/script.cs", "print(1)");

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetDirectoryListingQueryHandler());

        return new Game(
            new GameState(player, network, DateTimeOffset.UtcNow, fileSystem),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
    }
}
