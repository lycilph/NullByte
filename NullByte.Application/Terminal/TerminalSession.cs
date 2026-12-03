using System.Collections.ObjectModel;

namespace NullByte.Application.Terminal;

public sealed class TerminalSession : ITerminalSession
{
    private readonly List<TerminalOutputEntry> output =
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.Narrative),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands when the game runtime is connected.", TerminalOutputKind.System),
        new(string.Empty),
        new("Status")
    ];

    private readonly ReadOnlyCollection<TerminalOutputEntry> readOnlyOutput;

    public TerminalSession()
    {
        readOnlyOutput = output.AsReadOnly();
    }

    public string Prompt => "root@nullbyte:~$";

    public IReadOnlyList<TerminalOutputEntry> Output => readOnlyOutput;

    public event Action<TerminalOutputEntry>? OutputAdded;

    public void AppendOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        output.Add(entry);
        OutputAdded?.Invoke(entry);
    }
}
