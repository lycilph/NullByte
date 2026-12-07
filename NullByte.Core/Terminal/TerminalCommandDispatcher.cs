using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;

namespace NullByte.Core.Terminal;

/// <summary>
/// Translates terminal input into application queries and typed game commands.
/// </summary>
public sealed class TerminalCommandDispatcher : ITerminalCommandDispatcher, IDisposable
{
    private static readonly Actor TerminalActor = new(ActorKind.Terminal, "");
    private readonly IGameSession session;
    private readonly TerminalCommandLineParser parser = new();
    private IGame game;
    private IDisposable? gameViewSubscription;
    private TerminalOperationProgress? activeOperation;

    public TerminalCommandDispatcher(IGame game)
        : this(new GameSession(game))
    {
    }

    public TerminalCommandDispatcher(IGameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
        game = session.Current;
        session.Changed += OnSessionChanged;
        SubscribeToGame(game);
    }

    public event Action<TerminalOutputEntry>? OutputProduced;

    public event Action<TerminalOperationProgress?>? OperationProgressChanged;

    public TerminalOperationProgress? ActiveOperation => Volatile.Read(ref activeOperation);

    public void Dispose()
    {
        session.Changed -= OnSessionChanged;
        gameViewSubscription?.Dispose();
    }

    private void OnSessionChanged(IGame replacement)
    {
        Volatile.Write(ref game, replacement);
        SubscribeToGame(replacement);
    }

    private void SubscribeToGame(IGame currentGame)
    {
        gameViewSubscription?.Dispose();
        gameViewSubscription = currentGame.Views.Subscribe(new GameViewObserver(this));
        OnGameViewChanged(currentGame.Current);
    }

    private IGame CurrentGame => Volatile.Read(ref game);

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

        var arguments = parsed.Arguments;
        if (arguments.Count == 0)
            return TerminalCommandResult.Continue();

        return arguments[0].ToLowerInvariant() switch
        {
            "help" => TerminalCommandResult.Continue(
                new TerminalOutputEntry("Available commands:", TerminalOutputKind.Narrative),
                new TerminalOutputEntry("  help             Show this command list."),
                new TerminalOutputEntry("  status           Show player and runtime status."),
                new TerminalOutputEntry("  network          List discovered servers and connections."),
                new TerminalOutputEntry("  hack <hostname>  Start a timed hack operation."),
                new TerminalOutputEntry("  cancel           Cancel operations owned by this terminal."),
                new TerminalOutputEntry("  clear            Clear the terminal output."),
                new TerminalOutputEntry("  test multi word  Verify multi-word command parsing.")),
            "clear" => TerminalCommandResult.Clear(),
            "test" => TestCommand(arguments),
            "status" => ShowStatus(arguments),
            "network" => ShowNetwork(arguments),
            "hack" => StartHack(arguments),
            "cancel" => CancelOperations(arguments),
            _ => TerminalCommandResult.Continue(
                new TerminalOutputEntry($"Unknown command: {command}", TerminalOutputKind.System),
                new TerminalOutputEntry("Type 'help' to see the available commands.", TerminalOutputKind.System))
        };
    }

    private static TerminalCommandResult TestCommand(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 3
            || !string.Equals(arguments[1], "multi", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(arguments[2], "word", StringComparison.OrdinalIgnoreCase))
        {
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: test multi word", TerminalOutputKind.System));
        }

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry(
                "Multi-word command recognized: test multi word.",
                TerminalOutputKind.Narrative));
    }

    private TerminalCommandResult ShowStatus(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return Usage("status");

        var currentGame = CurrentGame;
        var view = currentGame.Current;
        var elapsed = currentGame.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        List<TerminalOutputEntry> output =
        [
            new($"Player funds: ${view.PlayerMoney:N0}"),
            new($"Discovered servers: {view.Servers.Length}"),
            new($"Game time: {elapsed}"),
            new($"Game speed: {currentGame.Clock.SpeedMultiplier:0.##}x"),
            new($"Active operations: {view.Operations.Length}")
        ];

        foreach (var operation in view.Operations)
        {
            var progress = operation.Elapsed.TotalSeconds / operation.Duration.TotalSeconds * 100;
            output.Add(new TerminalOutputEntry(
                $"  {operation.Type} {operation.Target}: {progress:0}%"));
        }

        return new TerminalCommandResult(false, output);
    }

    private TerminalCommandResult ShowNetwork(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return Usage("network");

        var servers = CurrentGame.Current.Servers;
        var namesById = servers.ToDictionary(server => server.Id, server => server.Hostname);
        List<TerminalOutputEntry> output =
        [
            new("Discovered network:", TerminalOutputKind.Narrative)
        ];

        foreach (var server in servers.OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase))
        {
            var connections = server.ConnectedServerIds
                .Where(namesById.ContainsKey)
                .Select(id => namesById[id])
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            output.Add(new TerminalOutputEntry(
                $"  {server.Hostname,-16} {(server.HasRootAccess ? "[root]" : "[no access]"),-12} " +
                $"money ${server.Money:N0}/${server.MaximumMoney:N0}"));
            output.Add(new TerminalOutputEntry(
                $"    connections: {(connections.Length > 0 ? string.Join(", ", connections) : "none")}"));
        }

        return new TerminalCommandResult(false, output);
    }

    private TerminalCommandResult StartHack(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 2)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: hack <hostname>", TerminalOutputKind.System));

        var hostname = arguments[1];
        SetActiveOperation(new TerminalOperationProgress("hack", hostname, 0));
        var operation = CurrentGame.SubmitAsync(new HackCommand(hostname), TerminalActor);
        _ = ReportHackCompletionAsync(hostname, operation);
        return TerminalCommandResult.Continue(
            new TerminalOutputEntry($"Initiating hack against {hostname}...", TerminalOutputKind.Narrative));
    }

    private TerminalCommandResult CancelOperations(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return Usage("cancel");

        _ = ReportCancellationAsync();
        return TerminalCommandResult.Continue(
            new TerminalOutputEntry("Cancellation requested for terminal-owned operations.", TerminalOutputKind.System));
    }

    private async Task ReportHackCompletionAsync(
        string hostname,
        Task<CommandResult<HackResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                SetActiveOperation(null);
                Publish(new TerminalOutputEntry(
                    result.Code == "operation-canceled"
                        ? $"Hack against {hostname} canceled."
                        : result.Message ?? $"Hack against {hostname} failed ({result.Code}).",
                    TerminalOutputKind.System));
                return;
            }

            SetActiveOperation(null);
            var outcome = result.Value;
            Publish(outcome.Succeeded
                ? new TerminalOutputEntry(
                    $"Hack against {hostname} succeeded. ${outcome.MoneyTransferred:N0} transferred.",
                    TerminalOutputKind.Narrative)
                : new TerminalOutputEntry(
                    $"Hack against {hostname} completed unsuccessfully. No money transferred.",
                    TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            SetActiveOperation(null);
            Publish(new TerminalOutputEntry(
                $"Hack against {hostname} could not be completed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }

    private async Task ReportCancellationAsync()
    {
        try
        {
            var result = await CurrentGame.SubmitAsync(
                new CancelOwnedOperationsCommand(),
                TerminalActor).ConfigureAwait(false);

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

    private sealed class GameViewObserver(TerminalCommandDispatcher dispatcher) : IObserver<GameView>
    {
        public void OnNext(GameView value) => dispatcher.OnGameViewChanged(value);
        public void OnError(Exception error) => dispatcher.SetActiveOperation(null);
        public void OnCompleted() => dispatcher.SetActiveOperation(null);
    }

    private void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);

    private static TerminalCommandResult Usage(string command) =>
        TerminalCommandResult.Continue(
            new TerminalOutputEntry($"Usage: {command}", TerminalOutputKind.System));
}
