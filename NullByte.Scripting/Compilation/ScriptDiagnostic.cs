namespace NullByte.Scripting.Compilation;

/// <summary>Severity of a diagnostic reported for player-written script source.</summary>
public enum ScriptDiagnosticSeverity
{
    Warning,
    Error,
}

/// <summary>
/// Describes a compiler or safety diagnostic in player-written source code.
/// Line/column are 1-based and refer to <paramref name="File"/> when set.
/// </summary>
public sealed record ScriptDiagnostic(
    string Id,
    string Message,
    ScriptDiagnosticSeverity Severity,
    int Line,
    int Column,
    string? File = null,
    int EndLine = 0,
    int EndColumn = 0)
{
    public override string ToString() =>
        Line > 0
            ? $"{File ?? "script.cs"}({Line},{Column}): {Severity.ToString().ToLowerInvariant()} {Id}: {Message}"
            : $"{Severity.ToString().ToLowerInvariant()} {Id}: {Message}";
}
