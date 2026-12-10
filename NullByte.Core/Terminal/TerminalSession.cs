using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.Core.Terminal;

/// <summary>
/// Owns the terminal transcript and coordinates submitted commands.
/// Background notifications are marshaled to the captured synchronization context.
/// </summary>
public sealed class TerminalSession : ITerminalSession
{
    private readonly ICommandDispatcher commandDispatcher;
    private readonly IGameSession? gameSession;
    private readonly SynchronizationContext? synchronizationContext = SynchronizationContext.Current;
    private readonly Lock sync = new();
    private IDisposable? gameEventSubscription;
    private PlayerLocation? currentLocation;
    private string currentDirectory = string.Empty;
    private int disposed;

    private readonly List<TerminalOutputEntry> output =
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.Narrative),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands.", TerminalOutputKind.System),
        new(string.Empty)
    ];

    public TerminalSession(ICommandDispatcher commandDispatcher, IGameSession? gameSession = null)
    {
        ArgumentNullException.ThrowIfNull(commandDispatcher);
        this.commandDispatcher = commandDispatcher;
        this.gameSession = gameSession;
        this.commandDispatcher.OutputProduced += AppendOutput;
        this.commandDispatcher.OperationProgressChanged += OnOperationProgressChanged;

        if (gameSession is not null)
        {
            gameSession.Changed += OnGameSessionChanged;
            SubscribeToGame(gameSession.Current);
        }
    }

    public string Prompt
    {
        get
        {
            var location = Volatile.Read(ref currentLocation);
            if (location?.Hostname is null)
                return "guest@nullbyte $ ";

            var user = location.HasRootAccess ? "root" : "guest";
            var directory = Volatile.Read(ref currentDirectory);
            var directoryPart = string.IsNullOrEmpty(directory) ? string.Empty : $":/{directory}";
            return $"{user}@{location.Hostname}{directoryPart} $ ";
        }
    }

    public IReadOnlyList<TerminalOutputEntry> Output
    {
        get
        {
            lock (sync)
                return output.ToArray();
        }
    }

    public event Action<TerminalOutputEntry>? OutputAdded;
    public event Action? PromptChanged;
    public event Action<string>? EditorOpenRequested;
    public event Action? OutputCleared;
    public bool IsBusy => ActiveOperation is not null;
    public TerminalOperationProgress? ActiveOperation => commandDispatcher.ActiveOperation;
    public event Action? OperationStateChanged;

    public Task<CompletionResult> CompleteAsync(
        string input,
        int cursorPosition,
        CancellationToken cancellationToken = default) =>
        commandDispatcher.CompleteAsync(input, cursorPosition, cancellationToken);

    public void SubmitCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var submittedCommand = command.Trim();
        if (submittedCommand.Length == 0)
            return;

        if (IsBusy && !string.Equals(
                submittedCommand.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0],
                "cancel",
                StringComparison.OrdinalIgnoreCase))
            return;

        AppendOutput(new TerminalOutputEntry($"{Prompt}{submittedCommand}", TerminalOutputKind.Command));

        var result = commandDispatcher.Dispatch(submittedCommand);
        if (result.ClearOutput)
        {
            lock (sync)
                output.Clear();

            Publish(() => OutputCleared?.Invoke());
        }

        foreach (var entry in result.Output)
            AppendOutput(entry);

        if (result.OpenEditorPath is { } path)
            Publish(() => EditorOpenRequested?.Invoke(path));
    }

    public void AppendOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (sync)
            output.Add(entry);

        Publish(() => OutputAdded?.Invoke(entry));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        commandDispatcher.OutputProduced -= AppendOutput;
        commandDispatcher.OperationProgressChanged -= OnOperationProgressChanged;
        if (gameSession is not null)
            gameSession.Changed -= OnGameSessionChanged;
        gameEventSubscription?.Dispose();
    }

    private void OnGameSessionChanged(IGame replacement) => SubscribeToGame(replacement);

    private void SubscribeToGame(IGame game)
    {
        gameEventSubscription?.Dispose();
        gameEventSubscription = game.Events.Subscribe(new GameEventObserver(this));
    }

    private void OnGameEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case PlayerLocationChangedEvent location:
                Volatile.Write(ref currentLocation, new PlayerLocation(location.Hostname, location.HasRootAccess));
                Publish(() => PromptChanged?.Invoke());
                break;
            case WorkingDirectoryChangedEvent directory:
                Volatile.Write(ref currentDirectory, directory.CurrentDirectory);
                Publish(() => PromptChanged?.Invoke());
                break;
        }
    }

    private void OnOperationProgressChanged(TerminalOperationProgress? operation) =>
        Publish(() => OperationStateChanged?.Invoke());

    private void Publish(Action notification)
    {
        if (synchronizationContext is not null &&
            SynchronizationContext.Current != synchronizationContext)
        {
            synchronizationContext.Post(_ => notification(), null);
            return;
        }

        notification();
    }

    private sealed record PlayerLocation(string? Hostname, bool HasRootAccess);

    private sealed class GameEventObserver(TerminalSession session) : IObserver<GameEvent>
    {
        public void OnNext(GameEvent value) => session.OnGameEvent(value);
        public void OnError(Exception error) =>
            System.Diagnostics.Trace.TraceError("Terminal game-event stream failed: {0}", error);
        public void OnCompleted() { }
    }
}
