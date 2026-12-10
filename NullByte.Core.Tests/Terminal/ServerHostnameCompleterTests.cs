using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Terminal;
using NullByte.Core.Terminal.Commands;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Terminal;

public sealed class ServerHostnameCompleterTests
{
    [Fact]
    public async Task GetCompletions_CurrentNetworkContainsDiscoveredServers_ReturnsTheirHostnames()
    {
        await using var game = CreateGame();
        var context = new CompletionContext(["hack"], "foo", 0, game, null);
        var completer = new ServerHostnameCompleter();

        var suggestions = await completer.GetCompletionsAsync(context);

        Assert.Equal(
            new[] { "foodnstuff", "home" },
            suggestions.Select(suggestion => suggestion.ReplacementText));
    }

    [Fact]
    public async Task GetCompletions_SecondArgument_ReturnsNoSuggestions()
    {
        await using var game = CreateGame();
        var context = new CompletionContext(["hack", "home"], "", 1, game, null);
        var completer = new ServerHostnameCompleter();

        var suggestions = await completer.GetCompletionsAsync(context);

        Assert.Empty(suggestions);
    }

    [Fact]
    public async Task ConnectCompleter_OnlySuggestsAdjacentDiscoveredServersForFirstArgument()
    {
        await using var game = CreateGame();
        var completer = new Connect();

        var firstArgument = await completer.GetCompletionsAsync(new CompletionContext(
            ["connect"], "", 0, game, null));
        var secondArgument = await completer.GetCompletionsAsync(new CompletionContext(
            ["connect", "foodnstuff"], "", 1, game, null));

        Assert.Equal("foodnstuff", Assert.Single(firstArgument).ReplacementText);
        Assert.Empty(secondArgument);
    }

    private static Game CreateGame()
    {
        var homeId = new ServerId(Guid.NewGuid());
        var remoteId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 4));
        network.AddServer(new Server(remoteId, "foodnstuff", 0, 0, 1, 1, 4));
        network.Connect(homeId, remoteId);

        var player = new Player(0, homeId);
        player.DiscoverServer(remoteId);
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());

        return new Game(
            new GameState(player, network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
    }
}
