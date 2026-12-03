namespace NullByte.Core.Terminal;

public interface ITerminalSession
{
    string Prompt { get; }

    IReadOnlyList<TerminalOutputEntry> Output { get; }

    event Action<TerminalOutputEntry>? OutputAdded;

    event Action? OutputCleared;

    void SubmitCommand(string command);

    void AppendOutput(TerminalOutputEntry entry);
}
