namespace NullByte.Application.Terminal;

public interface ITerminalSession
{
    string Prompt { get; }

    IReadOnlyList<TerminalOutputEntry> Output { get; }

    event Action<TerminalOutputEntry>? OutputAdded;

    void AppendOutput(TerminalOutputEntry entry);
}
