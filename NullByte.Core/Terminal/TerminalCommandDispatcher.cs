using NullByte.Core.GameRuntime;

namespace NullByte.Core.Terminal;

/// <summary>
/// Parses terminal input and delegates execution to registered terminal commands.
/// </summary>
public sealed class TerminalCommandDispatcher : ITerminalCommandDispatcher, IDisposable
{
    private readonly IGameSession session;
    private readonly TerminalCommandRegistry registry;
    private readonly TerminalCommandLineParser parser = new();
    private readonly TerminalCommandCompletionService completionService;
    private readonly TerminalCommandContext commandContext;
    private IDisposable? gameViewSubscription;
    private TerminalOperationProgress? activeOperation;

    public TerminalCommandDispatcher(IGame game)
        : this(new GameSession(game), TerminalCommandRegistryFactory.CreateDefault())
    {
    }

    public TerminalCommandDispatcher(IGameSession session)
        : this(session, TerminalCommandRegistryFactory.CreateDefault())
    {
    }

    public TerminalCommandDispatcher(IGameSession session, TerminalCommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(registry);

        this.session = session;
        this.registry = registry;
        completionService = new TerminalCommandCompletionService(registry, parser);
        commandContext = new TerminalCommandContext(session, Publish, SetActiveOperation);
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public event Action<TerminalOutputEntry>? OutputProduced;

    public event Action<TerminalOperationProgress?>? OperationProgressChanged;

    public TerminalOperationProgress? ActiveOperation => Volatile.Read(ref activeOperation);

    public void Dispose()
    {
        session.Changed -= OnSessionChanged;
        gameViewSubscription?.Dispose();
    }

    public TerminalCommandCompletionResult Complete(string input, int cursorPosition) =>
        completionService.Complete(input, cursorPosition, commandContext);

    public TerminalCommandResult Dispatch(string command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var parsed = parser.Parse(command);
        if (!parsed.IsSuccess)
        {
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry(
                    $"Invalid command line: {parsed.ErrorMessage}",
                    TerminalOutputKind.System));
        }

        if (parsed.Arguments.Count == 0)
            return TerminalCommandResult.Continue();

        if (!registry.TryResolveCommand(parsed.Arguments, out var registeredCommand, out var consumedTokenCount)
            || registeredCommand is null)
        {
            var incompleteCommand = FindIncompleteCommandPath(parsed.Arguments);
            if (incompleteCommand is not null)
            {
                return TerminalCommandResult.Continue(
                    new TerminalOutputEntry($"Usage: {incompleteCommand.Descriptor.Usage}", TerminalOutputKind.System));
            }

            return TerminalCommandResult.Continue(
                new TerminalOutputEntry($"Unknown command: {command}", TerminalOutputKind.System),
                new TerminalOutputEntry("Type 'help' to see the available commands.", TerminalOutputKind.System));
        }

        var arguments = parsed.Arguments.Skip(consumedTokenCount).ToArray();
        return registeredCommand.Execute(commandContext, arguments);
    }

    private ITerminalCommand? FindIncompleteCommandPath(IReadOnlyList<string> arguments)
    {
        foreach (var command in registry.Commands)
        {
            var paths = new[] { command.Descriptor.Name }
                .Concat(command.Descriptor.Aliases ?? []);

            foreach (var path in paths)
            {
                var tokens = path.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (arguments.Count >= tokens.Length)
                    continue;

                var isPrefix = arguments
                    .Select((argument, index) => string.Equals(
                        argument,
                        tokens[index],
                        StringComparison.OrdinalIgnoreCase))
                    .All(matches => matches);

                if (isPrefix)
                    return command;
            }
        }

        return null;
    }

    private void OnSessionChanged(IGame replacement) => SubscribeToGame(replacement);

    private void SubscribeToGame(IGame currentGame)
    {
        gameViewSubscription?.Dispose();
        gameViewSubscription = currentGame.Views.Subscribe(new GameViewObserver(this));
        OnGameViewChanged(currentGame.Current);
    }

    private void OnGameViewChanged(GameView view)
    {
        var operation = view.Operations
            .Where(candidate => candidate.Owner.Kind == ActorKind.Terminal)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .FirstOrDefault();

        SetActiveOperation(operation is null
            ? null
            : new TerminalOperationProgress(
                operation.Type,
                operation.Target,
                operation.Duration <= TimeSpan.Zero
                    ? 0
                    : Math.Clamp(operation.Elapsed.TotalSeconds / operation.Duration.TotalSeconds, 0, 1)));
    }

    private void SetActiveOperation(TerminalOperationProgress? operation)
    {
        var previous = Volatile.Read(ref activeOperation);
        if (previous == operation)
            return;

        Volatile.Write(ref activeOperation, operation);
        OperationProgressChanged?.Invoke(operation);
    }

    private void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);

    private sealed class GameViewObserver(TerminalCommandDispatcher dispatcher) : IObserver<GameView>
    {
        public void OnNext(GameView value) => dispatcher.OnGameViewChanged(value);
        public void OnError(Exception error) => dispatcher.SetActiveOperation(null);
        public void OnCompleted() => dispatcher.SetActiveOperation(null);
    }
}
