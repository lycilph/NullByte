namespace NullByte.Scripting;

/// <summary>
/// Indicates that player-authored source could not be compiled.
/// </summary>
public sealed class ScriptCompilationException(IReadOnlyList<string> diagnostics)
    : Exception(string.Join(Environment.NewLine, diagnostics))
{
    public IReadOnlyList<string> Diagnostics { get; } = diagnostics;
}
