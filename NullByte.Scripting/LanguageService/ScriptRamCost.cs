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

        var analysis = await AnalyzeAsync(request, cancellationToken).ConfigureAwait(false);
        var diagnostics = analysis.Diagnostics;
        if (diagnostics.Any(diagnostic =>
                diagnostic.Severity == NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error))
            return new ScriptRamCostResult(null, [], diagnostics);

        var compilation = analysis.Compilation;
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
                NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error,
                0,
                0,
                request.FileName,
                0,
                0);
            return new ScriptRamCostResult(null, [], [.. diagnostics, failure]);
        }
    }
}
