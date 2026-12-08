using System.Collections.Immutable;
using NullByte.Core.Terminal;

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

    private static GameServerView CreateServer(string id, string hostname) =>
        new(
            id,
            hostname,
            0,
            0,
            1,
            1,
            4,
            false,
            ImmutableArray<string>.Empty);
}
