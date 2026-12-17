using Microsoft.CodeAnalysis.CSharp;
using NullByte.Core.Scripting;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.LanguageService;

public sealed partial class ScriptLanguageService
{
    public async Task<ScriptRamCostResult> GetRamCostAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DocumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FileName);
        ArgumentNullException.ThrowIfNull(request.SourceText);
        ArgumentNullException.ThrowIfNull(request.IncludedFiles);

        var diagnostics = await GetDiagnosticsAsync(request, cancellationToken).ConfigureAwait(false);
        if (diagnostics.Any(diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error))
            return new ScriptRamCostResult(null, [], diagnostics);

        var prepared = await PrepareAsync(request, 0, cancellationToken).ConfigureAwait(false);
        var compilation = await prepared.Document.Project
            .GetCompilationAsync(cancellationToken).ConfigureAwait(false) as CSharpCompilation;
        if (compilation is null)
            return new ScriptRamCostResult(null, [], diagnostics);

        try
        {
            var (total, breakdown) = ScriptRamAnalyzer.CalculateWithBreakdown(
                compilation,
                compilation.SyntaxTrees);
            return new ScriptRamCostResult(
                total,
                breakdown.Select(component =>
                    new ScriptRamCostComponent(component.Label, component.CostGb)).ToArray(),
                diagnostics);
        }
        catch (InvalidOperationException exception)
        {
            var failure = new ScriptDiagnosticInfo(
                "NB1010",
                exception.Message,
                ScriptDiagnosticSeverity.Error,
                0,
                0,
                request.FileName,
                0,
                0);
            return new ScriptRamCostResult(null, [], [.. diagnostics, failure]);
        }
    }
}
