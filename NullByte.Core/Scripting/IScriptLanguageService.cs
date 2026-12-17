namespace NullByte.Core.Scripting;

/// <summary>
/// A source file captured for language analysis. Paths are virtual, server-relative
/// paths; source text is copied before the request leaves the game-thread boundary.
/// </summary>
public sealed record ScriptSourceFile(string Path, string SourceText);

/// <summary>How the editor initiated a completion request.</summary>
public enum ScriptCompletionTriggerKind
{
    Invoke,
    Insertion,
}

/// <summary>
/// Immutable input to a language-service request. The primary source is the
/// current editor buffer; included files are a consistent snapshot from the
/// document's origin server, not live VFS handles.
/// </summary>
public sealed record ScriptLanguageRequest(
    string DocumentId,
    string FileName,
    string SourceText,
    int CaretOffset,
    long DocumentVersion,
    IReadOnlyList<ScriptSourceFile> IncludedFiles)
{
    public ScriptCompletionTriggerKind TriggerKind { get; init; } = ScriptCompletionTriggerKind.Invoke;

    public char? TriggerCharacter { get; init; }
}

/// <summary>A text edit expressed in offsets in the player's primary source buffer.</summary>
public sealed record ScriptTextChange(int Start, int Length, string NewText);

/// <summary>
/// One editor-neutral C# completion candidate. Roslyn and editor-specific
/// objects are deliberately not exposed across this boundary.
/// </summary>
public sealed record ScriptCompletionItem(
    string DisplayText,
    string Kind,
    string SortText,
    IReadOnlyList<ScriptTextChange> Changes,
    int NewCaretOffset,
    bool IncludesCommitCharacter = false,
    string? Detail = null,
    string? Documentation = null,
    double? RamCost = null);

/// <summary>
/// Completion results correlated to the exact document snapshot and caret
/// position that produced them. Clients must discard results for stale state.
/// </summary>
public sealed record ScriptCompletionResult(
    string DocumentId,
    long DocumentVersion,
    int CaretOffset,
    IReadOnlyList<ScriptCompletionItem> Items);

/// <summary>Quick Info for the symbol under the caret.</summary>
public sealed record ScriptHoverResult(string Signature, string? Documentation, double? RamCost);

/// <summary>One parameter in a method signature.</summary>
public sealed record ScriptParameterHelp(string Label, string? Documentation);

/// <summary>One callable overload.</summary>
public sealed record ScriptSignature(
    string Label,
    string? Documentation,
    double? RamCost,
    int ActiveParameter,
    IReadOnlyList<ScriptParameterHelp> Parameters);

/// <summary>Signatures available at the current call site.</summary>
public sealed record ScriptSignatureHelp(IReadOnlyList<ScriptSignature> Signatures, int ActiveSignature);

/// <summary>A source location for a symbol; a null file identifies the active script.</summary>
public sealed record ScriptDefinitionResult(string? File, int Line, int Column);

/// <summary>One distinct Script API contribution to a script's static RAM requirement.</summary>
public sealed record ScriptRamCostComponent(string Label, double CostGb);

/// <summary>Static RAM analysis for one immutable script snapshot.</summary>
public sealed record ScriptRamCostResult(
    double? TotalGb,
    IReadOnlyList<ScriptRamCostComponent> Breakdown,
    IReadOnlyList<ScriptDiagnosticInfo> Diagnostics);

/// <summary>
/// Editor-neutral language intelligence for NullByte C# scripts. Implementations
/// must be safe for concurrent calls and must not read the game VFS directly.
/// </summary>
public interface IScriptLanguageService
{
    Task<ScriptCompletionResult> GetCompletionsAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);

    Task<ScriptHoverResult?> GetHoverAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);

    Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);

    Task<ScriptDefinitionResult?> GetDefinitionAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);

    Task<ScriptRamCostResult> GetRamCostAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default);
}
