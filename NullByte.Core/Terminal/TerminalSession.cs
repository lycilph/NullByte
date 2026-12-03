using System.Collections.ObjectModel;

namespace NullByte.Core.Terminal;

/// <summary>
/// Owns the terminal transcript and coordinates submitted commands.
/// </summary>
public sealed class TerminalSession : ITerminalSession
{
    private readonly ITerminalCommandDispatcher commandDispatcher;

    private readonly List<TerminalOutputEntry> output =
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.Narrative),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands.", TerminalOutputKind.System),
        new(string.Empty),
        new("Status")
    ];

    private readonly ReadOnlyCollection<TerminalOutputEntry> readOnlyOutput;

    public TerminalSession(ITerminalCommandDispatcher commandDispatcher)
    {
        ArgumentNullException.ThrowIfNull(commandDispatcher);

        this.commandDispatcher = commandDispatcher;
        readOnlyOutput = output.AsReadOnly();
    }

    public string Prompt => "root@nullbyte:~$";

    public IReadOnlyList<TerminalOutputEntry> Output => readOnlyOutput;

    public event Action<TerminalOutputEntry>? OutputAdded;

    public event Action? OutputCleared;

    public void SubmitCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var submittedCommand = command.Trim();
        if (submittedCommand.Length == 0)
        {
            return;
        }

        AppendOutput(new TerminalOutputEntry($"{Prompt} {submittedCommand}", TerminalOutputKind.Command));

        var result = commandDispatcher.Dispatch(submittedCommand);
        if (result.ClearOutput)
        {
            output.Clear();
            OutputCleared?.Invoke();
        }

        foreach (var entry in result.Output)
        {
            AppendOutput(entry);
        }
    }

    public void AppendOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        output.Add(entry);
        OutputAdded?.Invoke(entry);
    }
}
