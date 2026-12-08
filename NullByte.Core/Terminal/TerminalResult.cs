namespace NullByte.Core.Terminal;

public sealed record TerminalResult(
    bool ClearOutput,
    IReadOnlyList<TerminalOutputEntry> Output)
{
    public static TerminalResult Continue(params TerminalOutputEntry[] output) =>
        new(false, output);

    public static TerminalResult Clear() =>
        new(true, Array.Empty<TerminalOutputEntry>());
}
