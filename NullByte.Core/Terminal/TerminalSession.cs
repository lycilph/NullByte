namespace NullByte.Core.Terminal;

/// <summary>
/// Owns the terminal transcript and coordinates submitted commands.
/// Background command completions are marshaled to the captured synchronization context.
/// </summary>
public sealed class TerminalSession : ITerminalSession
{
    private readonly ITerminalCommandDispatcher commandDispatcher;
    private readonly SynchronizationContext? synchronizationContext = SynchronizationContext.Current;
    private readonly object sync = new();

    private readonly List<TerminalOutputEntry> output =
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.Narrative),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands.", TerminalOutputKind.System),
        new(string.Empty),
        new("Status")
    ];

    public TerminalSession(ITerminalCommandDispatcher commandDispatcher)
    {
        ArgumentNullException.ThrowIfNull(commandDispatcher);
        this.commandDispatcher = commandDispatcher;
        this.commandDispatcher.OutputProduced += AppendOutput;
    }

    public string Prompt => "root@nullbyte:~$";

    public IReadOnlyList<TerminalOutputEntry> Output
    {
        get
        {
            lock (sync)
                return output.ToArray();
        }
    }

    public event Action<TerminalOutputEntry>? OutputAdded;

    public event Action? OutputCleared;

    public void SubmitCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var submittedCommand = command.Trim();
        if (submittedCommand.Length == 0)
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
