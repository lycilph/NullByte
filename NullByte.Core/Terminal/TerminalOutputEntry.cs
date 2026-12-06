namespace NullByte.Core.Terminal;

public sealed record TerminalOutputEntry(string Text, TerminalOutputKind Kind = TerminalOutputKind.Output);

public enum TerminalOutputKind
{
    Output,
    System,
    Narrative,
    Command,
    Script
}
