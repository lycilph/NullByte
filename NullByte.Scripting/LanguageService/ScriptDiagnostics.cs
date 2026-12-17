using Microsoft.CodeAnalysis.CSharp;
using NullByte.Core.Scripting;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.LanguageService;

public sealed partial class ScriptLanguageService
{
    public async Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        var analysis = await AnalyzeAsync(request, cancellationToken).ConfigureAwait(false);
        return analysis.Diagnostics;
    }

    private async Task<ScriptAnalysis> AnalyzeAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DocumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FileName);
        ArgumentNullException.ThrowIfNull(request.SourceText);
        ArgumentNullException.ThrowIfNull(request.IncludedFiles);

        cancellationToken.ThrowIfCancellationRequested();
        var prepared = await PrepareAsync(request, 0, cancellationToken).ConfigureAwait(false);
        var compilation = await prepared.Document.Project
            .GetCompilationAsync(cancellationToken).ConfigureAwait(false) as CSharpCompilation;
        if (compilation is null)
            return new ScriptAnalysis(null, []);

        var trees = compilation.SyntaxTrees.ToArray();
        var diagnostics = new List<ScriptDiagnostic>(prepared.IncludeDiagnostics);

        diagnostics.AddRange(compilation.GetDiagnostics(cancellationToken)
            .Where(diagnostic => diagnostic.Severity is
                Microsoft.CodeAnalysis.DiagnosticSeverity.Error or
                Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
            .Select(diagnostic => ScriptCompiler.ConvertDiagnostic(diagnostic, request.FileName)));

        foreach (var tree in trees.Skip(1))
            diagnostics.AddRange(ScriptCompiler.CheckLibrary(tree));

        diagnostics.AddRange(ScriptSecurityAnalyzer.Analyze(compilation, trees));

        if (!diagnostics.Any(diagnostic =>
                diagnostic.Severity == NullByte.Scripting.Compilation.ScriptDiagnosticSeverity.Error))
        {
            try
            {
                _ = ScriptRamAnalyzer.CalculateWithBreakdown(compilation, trees);
            }
            catch (InvalidOperationException exception)
            {
                diagnostics.Add(new ScriptDiagnostic(
                    "NB1010",
                    exception.Message,
                    NullByte.Scripting.Compilation.ScriptDiagnosticSeverity.Error,
                    0,
                    0,
                    request.FileName));
            }
        }

        var mappedDiagnostics = diagnostics
            .DistinctBy(diagnostic => (
                diagnostic.Id,
                diagnostic.Message,
                diagnostic.File,
                diagnostic.Line,
                diagnostic.Column,
                diagnostic.EndLine,
                diagnostic.EndColumn))
            .OrderBy(diagnostic => diagnostic.File, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Column)
            .ThenBy(diagnostic => diagnostic.Id, StringComparer.Ordinal)
            .Select(diagnostic => new ScriptDiagnosticInfo(
                diagnostic.Id,
                diagnostic.Message,
                diagnostic.Severity == NullByte.Scripting.Compilation.ScriptDiagnosticSeverity.Error
                    ? NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error
                    : NullByte.Core.Scripting.ScriptDiagnosticSeverity.Warning,
                diagnostic.Line,
                diagnostic.Column,
                diagnostic.File,
                diagnostic.EndLine,
                diagnostic.EndColumn))
            .ToArray();

        return new ScriptAnalysis(compilation, mappedDiagnostics);
    }

    private sealed record ScriptAnalysis(
        CSharpCompilation? Compilation,
        IReadOnlyList<ScriptDiagnosticInfo> Diagnostics);
}
