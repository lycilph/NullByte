namespace NullByte.Presentation.Terminal;

public enum TerminalEntryKind
{
    Input,
    Output,
    Error,
    System
}

public sealed record TerminalEntry(string Text, TerminalEntryKind Kind = TerminalEntryKind.Output);
