namespace NullByte.Core.Terminal;

public sealed record TerminalResult(
    bool ClearOutput,
    IReadOnlyList<TerminalOutputEntry> Output,
    string? OpenEditorPath = null)
{
    public static TerminalResult Continue(params TerminalOutputEntry[] output) =>
        new(false, output);

    public static TerminalResult Clear() =>
        new(true, Array.Empty<TerminalOutputEntry>());

    public static TerminalResult OpenFileInEditor(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new(false, Array.Empty<TerminalOutputEntry>(), path);
    }
}
