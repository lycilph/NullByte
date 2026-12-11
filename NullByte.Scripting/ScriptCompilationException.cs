using NullByte.Scripting.Compilation;

namespace NullByte.Scripting;

/// <summary>
/// Indicates that player-authored source could not be compiled, or was
/// rejected by the scripting safety analysis.
/// </summary>
public sealed class ScriptCompilationException(IReadOnlyList<ScriptDiagnostic> diagnostics)
    : Exception(string.Join(Environment.NewLine, diagnostics.Select(diagnostic => diagnostic.ToString())))
{
    /// <summary>Structured diagnostics with source positions in player-written code.</summary>
    public IReadOnlyList<ScriptDiagnostic> StructuredDiagnostics { get; } = diagnostics;

    /// <summary>Rendered diagnostics, one per line.</summary>
    public IReadOnlyList<string> Diagnostics { get; } =
        diagnostics.Select(diagnostic => diagnostic.ToString()).ToArray();
}
