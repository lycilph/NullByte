using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandCompletionServiceTests
{
    [Fact]
    public async Task Complete_PartialMultiWordCommand_SuggestsNextPathToken()
    {
        await using var session = new GameSession(CreateGame());
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network scan"));
        registry.Register(new TestCommand("network status"));
        var service = new TerminalCommandCompletionService(
            registry,
            new TerminalCommandLineParser());

        var result = service.Complete(
            "network s",
            "network s".Length,
            CreateContext(session));

        Assert.Equal(
            new[] { "scan", "status" },
            result.Suggestions.Select(suggestion => suggestion.ReplacementText));
        Assert.Equal(
            new[] { "network scan", "network status" },
            result.Suggestions.Select(suggestion => suggestion.DisplayText));
        Assert.Equal(8, result.ReplacementStart);
        Assert.Equal(1, result.ReplacementLength);
    }

    [Fact]
    public async Task Complete_PartialMultiWordAlias_SuggestsRemainingAliasToken()
    {
        await using var session = new GameSession(CreateGame());
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network scan", aliases: ["net scan"]));
        var service = new TerminalCommandCompletionService(
            registry,
            new TerminalCommandLineParser());

        var result = service.Complete(
            "net s",
            "net s".Length,
            CreateContext(session));

        var suggestion = Assert.Single(result.Suggestions);
        Assert.Equal("net scan", suggestion.DisplayText);
        Assert.Equal("scan", suggestion.ReplacementText);
        Assert.Equal(4, result.ReplacementStart);
        Assert.Equal(1, result.ReplacementLength);
    }

    [Fact]
    public async Task Complete_AfterMultiWordAlias_UsesResolvedCommandCompleter()
    {
        await using var session = new GameSession(CreateGame());
        var completer = new RecordingCompleter();
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand(
            "network scan",
            aliases: ["net scan"],
            completer: completer));
        var service = new TerminalCommandCompletionService(
            registry,
            new TerminalCommandLineParser());

        var result = service.Complete(
            "net scan rem",
            "net scan rem".Length,
            CreateContext(session));

        Assert.Equal("remote-host", Assert.Single(result.Suggestions).ReplacementText);
        Assert.NotNull(completer.Context);
        Assert.Empty(completer.Context.Arguments);
        Assert.Equal(0, completer.Context.ArgumentIndex);
        Assert.Equal("rem", completer.Context.CurrentArgument);
    }

    [Fact]
    public async Task Complete_AfterMultiWordCanonicalCommand_UsesCommandCompleter()
    {
        await using var session = new GameSession(CreateGame());
        var completer = new RecordingCompleter();
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network scan", completer: completer));
        var service = new TerminalCommandCompletionService(
            registry,
            new TerminalCommandLineParser());

        var result = service.Complete(
            "network scan remote",
            "network scan remote".Length,
            CreateContext(session));

        Assert.Equal("remote-host", Assert.Single(result.Suggestions).ReplacementText);
        Assert.Equal(0, completer.Context!.ArgumentIndex);
    }

    private static TerminalCommandContext CreateContext(GameSession session) =>
        new(session, _ => { }, _ => { });

    private static Game CreateGame()
    {
        var network = new Network();
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true));

        return new Game(
            new GameState(new Player(0), network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance);
    }

    private sealed class TestCommand(
        string name,
        IReadOnlyList<string>? aliases = null,
        ITerminalCommandCompleter? completer = null) : ITerminalCommand, ITerminalCommandCompleter
    {
        public TerminalCommandDescriptor Descriptor { get; } =
            new(name, $"The {name} command", name, aliases);

        public TerminalCommandResult Execute(
            TerminalCommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalCommandResult.Continue();

        public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
            TerminalCommandCompletionContext context) =>
            completer?.GetCompletions(context) ?? [];
    }

    private sealed class RecordingCompleter : ITerminalCommandCompleter
    {
        public TerminalCommandCompletionContext? Context { get; private set; }

        public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
            TerminalCommandCompletionContext context)
        {
            Context = context;
            return [new TerminalCommandSuggestion("remote-host", "remote-host")];
        }
    }
}
