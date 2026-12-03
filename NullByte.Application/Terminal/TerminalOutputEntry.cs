namespace NullByte.Application.Terminal;

public sealed record TerminalOutputEntry(string Text, TerminalOutputKind Kind = TerminalOutputKind.Output);

public enum TerminalOutputKind
{
    Output,
    System,
    Narrative
}
