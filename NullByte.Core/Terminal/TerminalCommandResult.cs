namespace NullByte.Core.Terminal;

public sealed record TerminalCommandResult(
    bool ClearOutput,
    IReadOnlyList<TerminalOutputEntry> Output)
{
    public static TerminalCommandResult Continue(params TerminalOutputEntry[] output) =>
        new(false, output);

    public static TerminalCommandResult Clear() =>
        new(true, Array.Empty<TerminalOutputEntry>());
}
