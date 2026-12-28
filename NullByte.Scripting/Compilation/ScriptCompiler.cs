using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Compiles top-level C# script statements into an in-memory assembly.
/// Syntax errors are reported against the player's own text; the generated
/// wrapper (plus any <c>#include</c> libraries) is then checked by the
/// security analyzer and measured by the RAM analyzer before emission.
/// </summary>
internal sealed class ScriptCompiler
{
    private const string GeneratedTypeName = "__NullByteScript";

    internal static CSharpParseOptions ParseOptions => ScriptCompilationEnvironment.ParseOptions;

    public async Task<ScriptCompilation> CompileAsync(
        string source,
        string filename = "script.cs",
        Func<string, Task<string?>>? readInclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        readInclude ??= static _ => Task.FromResult<string?>(null);
        var graph = await new ScriptIncludeResolver(readInclude).ResolveAsync(filename, source, cancellationToken)
            .ConfigureAwait(false);
        if (graph.HasErrors)
            return new ScriptCompilation([], graph.Diagnostics, 0, []);

        return CompileResolved(source, filename, graph);
    }

    /// <summary>
    /// Parses, analyzes and emits an already resolved include graph. The include graph is
    /// resolved separately so the compilation cache can key on every resolved file's path and
    /// content before deciding whether to reuse a previous compilation.
    /// </summary>
    internal ScriptCompilation CompileResolved(string source, string filename, ScriptIncludeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        ArgumentNullException.ThrowIfNull(graph);

        if (graph.HasErrors)
            return new ScriptCompilation([], graph.Diagnostics, 0, []);

        // Parse every file with its #include lines blanked, so line numbers stay the player's own.
        var originalText = SourceText.From(ScriptIncludeScanner.Blank(source, graph.Root.Directives), Encoding.UTF8);
        var originalTree = CSharpSyntaxTree.ParseText(originalText, ParseOptions, filename);
        var includeTrees = graph.Includes
            .Select(include => CSharpSyntaxTree.ParseText(
                SourceText.From(ScriptIncludeScanner.Blank(include.Source, include.Directives), Encoding.UTF8),
                ParseOptions,
                include.Path))
            .ToArray();

        var diagnostics = new List<ScriptDiagnostic>();
        foreach (var tree in includeTrees.Prepend(originalTree))
        {
            diagnostics.AddRange(tree.GetDiagnostics()
                .Where(IsReportedDiagnostic)
                .Select(diagnostic => ConvertDiagnostic(diagnostic, filename)));
        }

        foreach (var tree in includeTrees)
            diagnostics.AddRange(CheckLibrary(tree));

        if (diagnostics.Any(diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error))
            return new ScriptCompilation([], diagnostics, 0, []);

        var generatedSource = ScriptSourceGenerator.GenerateMapped(
            originalText, originalTree.GetCompilationUnitRoot(), filename);
        var generatedTree = CSharpSyntaxTree.ParseText(
            SourceText.From(generatedSource.Text, Encoding.UTF8),
            ParseOptions,
            path: "NullByte.Script.g.cs");

        var compilation = CSharpCompilation.Create(
            $"NullByte.Script.{Guid.NewGuid():D}",
            [generatedTree, .. includeTrees],
            ScriptCompilationEnvironment.MetadataReferences,
            ScriptCompilationEnvironment.CompilationOptions);

        var trees = new[] { generatedTree }.Concat(includeTrees).ToArray();
        diagnostics.AddRange(ScriptSecurityAnalyzer.Analyze(compilation, trees));
        if (diagnostics.Any(diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error))
            return new ScriptCompilation([], diagnostics, 0, []);

        double ramCost;
        IReadOnlyList<RamCostComponent> ramBreakdown;
        try
        {
            (ramCost, ramBreakdown) = ScriptRamAnalyzer.CalculateWithBreakdown(compilation, trees);
        }
        catch (InvalidOperationException exception)
        {
            return new ScriptCompilation(
                [],
                [new ScriptDiagnostic("NB1010", exception.Message, ScriptDiagnosticSeverity.Error, 1, 1, filename, 1, 1)],
                0,
                []);
        }

        using var assemblyStream = new MemoryStream();
        var emitResult = compilation.Emit(assemblyStream);
        diagnostics.AddRange(emitResult.Diagnostics
            .Where(IsReportedDiagnostic)
            .Select(diagnostic => ConvertDiagnostic(diagnostic, filename)));
        diagnostics = diagnostics.Distinct().ToList();

        return emitResult.Success
            ? new ScriptCompilation(assemblyStream.ToArray(), diagnostics, ramCost, ramBreakdown)
            : new ScriptCompilation([], diagnostics, 0, []);
    }

    // A library is usings and type declarations only: no entry point, no nb, nothing that runs.
    internal static IEnumerable<ScriptDiagnostic> CheckLibrary(SyntaxTree tree)
    {
        var statement = tree.GetCompilationUnitRoot().Members.OfType<GlobalStatementSyntax>().FirstOrDefault();
        if (statement is null)
            yield break;

        var span = tree.GetLineSpan(statement.Span);
        var position = span.StartLinePosition;
        yield return new ScriptDiagnostic(
            "NB1006",
            "An included file may only contain usings and type declarations. Put methods inside a static class.",
            ScriptDiagnosticSeverity.Error,
            position.Line + 1,
            position.Character + 1,
            tree.FilePath,
            span.EndLinePosition.Line + 1,
            span.EndLinePosition.Character + 1);
    }

    internal static ScriptDiagnostic ConvertDiagnostic(Diagnostic diagnostic, string filename)
    {
        var span = diagnostic.Location.GetMappedLineSpan();
        // Diagnostics in the generated wrapper itself have no player position;
        // attribute them to the player's file rather than the .g.cs name.
        var file = string.IsNullOrEmpty(span.Path) || span.Path.EndsWith(".g.cs", StringComparison.Ordinal)
            ? filename
            : span.Path;
        return new ScriptDiagnostic(
            diagnostic.Id,
            diagnostic.GetMessage(),
            diagnostic.Severity == DiagnosticSeverity.Error
                ? ScriptDiagnosticSeverity.Error
                : ScriptDiagnosticSeverity.Warning,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1,
            file,
            span.EndLinePosition.Line + 1,
            span.EndLinePosition.Character + 1);
    }

    private static bool IsReportedDiagnostic(Diagnostic diagnostic) =>
        diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning;

    internal const string ScriptTypeName = GeneratedTypeName;
}

internal sealed record ScriptCompilation(
    byte[] Assembly,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    double RamCost,
    IReadOnlyList<RamCostComponent> RamBreakdown)
{
    public bool Succeeded => Diagnostics.All(diagnostic => diagnostic.Severity != ScriptDiagnosticSeverity.Error);
}
