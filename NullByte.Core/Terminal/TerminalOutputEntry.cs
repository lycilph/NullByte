using System.Diagnostics;

namespace NullByte.Core.Terminal;

[DebuggerDisplay("{Kind}: {Text,nq}")]
public sealed record TerminalOutputEntry(
    string Text,
    TerminalOutputKind Kind = TerminalOutputKind.Output,
    string? NarrativeDeliveryId = null);

public enum TerminalOutputKind
{
    Output,
    System,
    Narrative,
    Command,
    Script
}
