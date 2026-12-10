namespace NullByte.Core.Terminal;

/// <summary>
/// Owns the terminal transcript and coordinates submitted commands.
/// Background command completions are marshaled to the captured synchronization context.
/// </summary>
public sealed class TerminalSession : ITerminalSession
{
    private readonly ICommandDispatcher commandDispatcher;
    private readonly SynchronizationContext? synchronizationContext = SynchronizationContext.Current;
    private readonly Lock sync = new();

    private readonly List<TerminalOutputEntry> output =
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.Narrative),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands.", TerminalOutputKind.System),
        new(string.Empty)
    ];

    public TerminalSession(ICommandDispatcher commandDispatcher)
    {
        ArgumentNullException.ThrowIfNull(commandDispatcher);
        this.commandDispatcher = commandDispatcher;
        this.commandDispatcher.OutputProduced += AppendOutput;
        this.commandDispatcher.OperationProgressChanged += OnOperationProgressChanged;
        this.commandDispatcher.PromptChanged += OnPromptChanged;
        this.commandDispatcher.EditorRequested += OnEditorRequested;
    }

    public string Prompt
    {
        get
        {
            var location = commandDispatcher.CurrentLocation;
            if (location is null)
                return "guest@nullbyte $ ";

            var user = location.HasRootAccess ? "root" : "guest";
            var directory = string.IsNullOrEmpty(location.CurrentDirectory)
                ? string.Empty
                : $":/{location.CurrentDirectory}";
            return $"{user}@{location.Hostname}{directory} $ ";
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

    public event Action<string>? EditorRequested;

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

        AppendOutput(new TerminalOutputEntry($"{Prompt} {submittedCommand}", TerminalOutputKind.Command));

        var result = commandDispatcher.Dispatch(submittedCommand);
        if (result.ClearOutput)
        {
            lock (sync)
                output.Clear();

            Publish(() => OutputCleared?.Invoke());
        }

        foreach (var entry in result.Output)
            AppendOutput(entry);
    }

    public void AppendOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (sync)
            output.Add(entry);

        Publish(() => OutputAdded?.Invoke(entry));
    }

    private void OnPromptChanged() => Publish(() => PromptChanged?.Invoke());

    private void OnEditorRequested(string path) => Publish(() => EditorRequested?.Invoke(path));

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
}
