using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using CommandContext = NullByte.Core.Terminal.CommandContext;
using TerminalCommand = NullByte.Core.Terminal.ICommand;

namespace NullByte.Core.Tests.Terminal;

public sealed class CompletionServiceTests
{
    [Fact]
    public async Task Complete_PartialMultiWordCommand_SuggestsNextPathToken()
    {
        await using var session = new GameSession(CreateGame());
        var registry = new CommandRegistry();
        registry.Register(new TestCommand("network scan"));
        registry.Register(new TestCommand("network status"));
        var service = new CompletionService(
            registry,
            new CommandLineParser());

        var result = await service.CompleteAsync(
            "network s",
            "network s".Length,
            CreateContext(session),
            TestContext.Current.CancellationToken);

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
        var registry = new CommandRegistry();
        registry.Register(new TestCommand("network scan", aliases: ["net scan"]));
        var service = new CompletionService(
            registry,
            new CommandLineParser());

        var result = await service.CompleteAsync(
            "net s",
            "net s".Length,
            CreateContext(session),
            TestContext.Current.CancellationToken);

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
        var registry = new CommandRegistry();
        registry.Register(new TestCommand(
            "network scan",
            aliases: ["net scan"],
            completer: completer));
        var service = new CompletionService(
            registry,
            new CommandLineParser());

        var result = await service.CompleteAsync(
            "net scan rem",
            "net scan rem".Length,
            CreateContext(session),
            TestContext.Current.CancellationToken);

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
        var registry = new CommandRegistry();
        registry.Register(new TestCommand("network scan", completer: completer));
        var service = new CompletionService(
            registry,
            new CommandLineParser());

        var result = await service.CompleteAsync(
            "network scan remote",
            "network scan remote".Length,
            CreateContext(session),
            TestContext.Current.CancellationToken);

        Assert.Equal("remote-host", Assert.Single(result.Suggestions).ReplacementText);
        Assert.Equal(0, completer.Context!.ArgumentIndex);
    }

    private static CommandContext CreateContext(GameSession session) =>
        new(session, _ => { }, _ => { }, () => new NoopDisposable());

    private sealed class NoopDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }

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
            AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
    }

    private sealed class TestCommand(
        string name,
        IReadOnlyList<string>? aliases = null,
        ICommandCompleter? completer = null) : TerminalCommand, ICommandCompleter
    {
        public CommandDescriptor Descriptor { get; } =
            new(name, $"The {name} command", name, aliases);

        public TerminalResult Execute(
            CommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalResult.Continue();

        public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(
            CompletionContext context) =>
            completer?.GetCompletionsAsync(context) ?? Task.FromResult<IReadOnlyList<CommandSuggestion>>([]);
    }

    private sealed class RecordingCompleter : ICommandCompleter
    {
        public CompletionContext? Context { get; private set; }

        public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(
            CompletionContext context)
        {
            Context = context;
            return Task.FromResult<IReadOnlyList<CommandSuggestion>>(
                [new CommandSuggestion("remote-host", "remote-host")]);
        }
    }
}
