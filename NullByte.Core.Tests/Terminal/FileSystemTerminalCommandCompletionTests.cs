using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.Terminal;
using NullByte.Core.Terminal.Commands;
using NullByte.Domain.Files;

namespace NullByte.Core.Tests.Terminal;

public sealed class FileSystemTerminalCommandCompletionTests
{
    [Fact]
    public void GetCompletions_ScpFirstArgument_SuggestsSourceFiles()
    {
        var completer = CreateCompleter();
        var context = CreateContext([], "tool", 0);

        var suggestions = completer.GetCompletions(context);

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/");
    }

    [Fact]
    public void GetCompletions_ScpLaterArgument_SuggestsSourceFilesAndDestinationServers()
    {
        var completer = CreateCompleter();
        var context = CreateContext(["tools/script.cs"], "", 1);

        var suggestions = completer.GetCompletions(context);

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/");
        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "remote-host");
    }

    [Fact]
    public void GetCompletions_ScpNestedSourceArgument_PreservesTypedDirectoryPrefix()
    {
        var completer = CreateCompleter();
        var context = CreateContext(["tools/script.cs"], "tools/", 1);

        var suggestions = completer.GetCompletions(context);

        Assert.Contains(suggestions, suggestion => suggestion.ReplacementText == "tools/script.cs");
    }

    private static FileSystemTerminalCommand CreateCompleter() =>
        new("scp", "Copy files to another server.", "scp <file...> <hostname>", FileOperationKind.Copy);

    private static CompletionContext CreateContext(
        IReadOnlyList<string> arguments,
        string currentArgument,
        int argumentIndex)
    {
        var server = new GameServerView(
            "server-1",
            "remote-host",
            0,
            0,
            1,
            1,
            8,
            true,
            ImmutableArray<string>.Empty);
        var gameView = new GameView(
            0,
            ImmutableArray.Create(server),
            discoveredServerIds: ImmutableArray.Create("server-1"),
            files: ImmutableArray.Create(
                new GameFileView("server-1", "tools", true),
                new GameFileView("server-1", "tools/script.cs", false, "print(1)")));
        return new CompletionContext(arguments, currentArgument, argumentIndex, gameView, null);
    }
}
