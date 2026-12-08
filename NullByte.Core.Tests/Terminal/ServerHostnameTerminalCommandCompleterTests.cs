using System.Collections.Immutable;
using NullByte.Core.Terminal;
using NullByte.Core.Terminal.Commands;

namespace NullByte.Core.Tests.Terminal;

public sealed class ServerHostnameTerminalCommandCompleterTests
{
    [Fact]
    public void GetCompletions_CurrentGameViewContainsServers_ReturnsTheirHostnames()
    {
        var gameView = new GameView(
            0,
            ImmutableArray.Create(
                CreateServer("1", "home"),
                CreateServer("2", "foodnstuff")),
            discoveredServerIds: ImmutableArray.Create("1", "2"));
        var context = new TerminalCommandCompletionContext(
            ["hack"],
            "foo",
            0,
            gameView,
            null);
        var completer = new ServerHostnameTerminalCommandCompleter();

        var suggestions = completer.GetCompletions(context);

        Assert.Equal(
            new[] { "foodnstuff", "home" },
            suggestions.Select(suggestion => suggestion.ReplacementText));
    }


    [Fact]
    public void GetCompletions_SecondArgument_ReturnsNoSuggestions()
    {
        var gameView = new GameView(
            0,
            ImmutableArray.Create(
                CreateServer("1", "home"),
                CreateServer("2", "foodnstuff")),
            discoveredServerIds: ImmutableArray.Create("1", "2"));
        var context = new TerminalCommandCompletionContext(
            ["hack", "home"],
            "",
            1,
            gameView,
            null);
        var completer = new ServerHostnameTerminalCommandCompleter();

        var suggestions = completer.GetCompletions(context);

        Assert.Empty(suggestions);
    }


    [Fact]
    public void ConnectCompleter_OnlySuggestsTheFirstArgument()
    {
        var gameView = new GameView(
            0,
            ImmutableArray.Create(
                CreateServer("1", "home", ["2"]),
                CreateServer("2", "foodnstuff")),
            currentServerId: "1");
        var completer = new ConnectTerminalCommand();

        var firstArgument = completer.GetCompletions(new TerminalCommandCompletionContext(
            ["connect"],
            "",
            0,
            gameView,
            null));
        var secondArgument = completer.GetCompletions(new TerminalCommandCompletionContext(
            ["connect", "foodnstuff"],
            "",
            1,
            gameView,
            null));

        Assert.Equal("foodnstuff", Assert.Single(firstArgument).ReplacementText);
        Assert.Empty(secondArgument);
    }

    private static GameServerView CreateServer(
        string id,
        string hostname,
        ImmutableArray<string> connectedServerIds = default) =>
        new(
            id,
            hostname,
            0,
            0,
            1,
            1,
            4,
            false,
            connectedServerIds.IsDefault ? ImmutableArray<string>.Empty : connectedServerIds);
}
