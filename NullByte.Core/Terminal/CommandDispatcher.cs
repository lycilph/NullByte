using NullByte.Core.GameRuntime;
using NullByte.Core.Gameplay;

namespace NullByte.Core.Terminal;

/// <summary>
/// Parses terminal input and delegates execution to registered terminal commands.
/// </summary>
public sealed class CommandDispatcher : ICommandDispatcher, IDisposable
{
    private readonly IGameSession session;
    private readonly CommandRegistry registry;
    private readonly CommandLineParser parser = new();
    private readonly CompletionService completionService;
    private readonly CommandContext commandContext;
    private IDisposable? gameViewSubscription;
    private TerminalOperationProgress? activeOperation;
    private int asyncOutputSequences;

    public CommandDispatcher(IGame game, CommandRegistry registry)
        : this(new GameSession(game), registry)
    {
    }

    public CommandDispatcher(IGameSession session, CommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(registry);

        this.session = session;
        this.registry = registry;
        completionService = new CompletionService(registry, parser);
        commandContext = new CommandContext(session, Publish, SetActiveOperation, BeginAsyncOutput);
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public event Action<TerminalOutputEntry>? OutputProduced;

    public event Action<TerminalOperationProgress?>? OperationProgressChanged;

    public event Action<bool>? AsyncOutputPendingChanged;

    public TerminalOperationProgress? ActiveOperation => Volatile.Read(ref activeOperation);

    public void Dispose()
    {
        session.Changed -= OnSessionChanged;
        gameViewSubscription?.Dispose();
    }

    public Task<CompletionResult> CompleteAsync(
        string input,
        int cursorPosition,
        CancellationToken cancellationToken = default) =>
        completionService.CompleteAsync(input, cursorPosition, commandContext, cancellationToken);

    public void CancelActiveOperation()
    {
        if (ActiveOperation is null)
            return;

        _ = CancelActiveOperationAsync();
    }

    private async Task CancelActiveOperationAsync()
    {
        try
        {
            var result = await session.Current.SubmitAsync(
                new CancelOwnedOperationsCommand(),
                CommandContext.TerminalActor).ConfigureAwait(false);
            Publish(new TerminalOutputEntry(
                result.IsSuccess
                    ? $"Canceled {result.Value} terminal-owned operation(s)."
                    : result.Message ?? "Could not cancel terminal operations.",
                TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            Publish(new TerminalOutputEntry(
                $"Could not cancel terminal operations: {exception.Message}",
                TerminalOutputKind.System));
        }
    }

    public TerminalResult Dispatch(string command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var parsed = parser.Parse(command);
        if (!parsed.IsSuccess)
        {
            return TerminalResult.Continue(
                new TerminalOutputEntry(
                    $"Invalid command line: {parsed.ErrorMessage}",
                    TerminalOutputKind.System));
        }

        if (parsed.Arguments.Count == 0)
            return TerminalResult.Continue();

        if (!registry.TryResolveCommand(parsed.Arguments, out var registeredCommand, out var consumedTokenCount)
            || registeredCommand is null)
        {
            var incompleteCommand = FindIncompleteCommandPath(parsed.Arguments);
            if (incompleteCommand is not null)
            {
                return TerminalResult.Continue(
                    new TerminalOutputEntry($"Usage: {incompleteCommand.Descriptor.Usage}", TerminalOutputKind.System));
            }

            var guidance = registry.TryGetCommand("help", out _)
                ? "Type 'help' to see the available commands."
                : "Type 'status' to inspect your current state.";
            return TerminalResult.Continue(
                new TerminalOutputEntry($"Unknown command: {command}", TerminalOutputKind.System),
                new TerminalOutputEntry(guidance, TerminalOutputKind.System));
        }

        var arguments = parsed.Arguments.Skip(consumedTokenCount).ToArray();
        return registeredCommand.Execute(commandContext, arguments);
    }

    private ICommand? FindIncompleteCommandPath(IReadOnlyList<string> arguments)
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
        gameViewSubscription = currentGame.Views.Subscribe(new GameDynamicViewObserver(this));
        OnGameDynamicViewChanged(currentGame.Current);
    }

    private void OnGameDynamicViewChanged(GameDynamicView view)
    {
        if (view.AvailableCapabilityIds.IsDefaultOrEmpty)
            registry.ClearAvailableCapabilityIds();
        else
            registry.SetAvailableCapabilityIds(view.AvailableCapabilityIds);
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

    private IDisposable BeginAsyncOutput()
    {
        if (Interlocked.Increment(ref asyncOutputSequences) == 1)
            AsyncOutputPendingChanged?.Invoke(true);

        return new AsyncOutputScope(this);
    }

    private void EndAsyncOutput()
    {
        var remaining = Interlocked.Decrement(ref asyncOutputSequences);
        if (remaining < 0)
            throw new InvalidOperationException("An asynchronous output scope was released more than once.");
        if (remaining == 0)
            AsyncOutputPendingChanged?.Invoke(false);
    }

    private void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);

    private sealed class AsyncOutputScope(CommandDispatcher dispatcher) : IDisposable
    {
        private CommandDispatcher? owner = dispatcher;

        public void Dispose() => Interlocked.Exchange(ref owner, null)?.EndAsyncOutput();
    }

    private sealed class GameDynamicViewObserver(CommandDispatcher dispatcher) : IObserver<GameDynamicView>
    {
        public void OnNext(GameDynamicView value) => dispatcher.OnGameDynamicViewChanged(value);
        public void OnError(Exception error) => dispatcher.SetActiveOperation(null);
        public void OnCompleted() => dispatcher.SetActiveOperation(null);
    }
}
