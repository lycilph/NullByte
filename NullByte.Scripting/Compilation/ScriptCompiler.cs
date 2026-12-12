using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using NullByte.Core.Scripting;
using NullByte.ScriptApi;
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

    private static readonly string[] AllowedPlatformAssemblies =
    [
        "System.Private.CoreLib.dll",
        "System.Runtime.dll",
        "System.Runtime.Extensions.dll",
        "System.Collections.dll",
        "System.Linq.dll",
        "System.Text.dll",
        "System.Threading.dll",
        "System.Threading.Tasks.dll",
        "netstandard.dll"
    ];

    internal static readonly CSharpParseOptions ParseOptions = new(
        languageVersion: LanguageVersion.Latest,
        documentationMode: DocumentationMode.Parse,
        kind: SourceCodeKind.Regular);

    private readonly IReadOnlyList<MetadataReference> references;

    public ScriptCompiler()
    {
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string
            ?? throw new InvalidOperationException("The trusted platform assemblies could not be determined.");

        references = platformAssemblies
            .Split(Path.PathSeparator)
            .Where(path => AllowedPlatformAssemblies.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(IScriptApi).Assembly.Location))
            .ToArray();
    }

    /// <param name="filename">Player-visible file name used in diagnostics and include-cycle detection.</param>
    /// <param name="readInclude">Reads an included file by normalized path, or null when missing.</param>
    public async Task<ScriptCompilation> CompileAsync(
        string source,
        string filename = "script.cs",
        Func<string, Task<string?>>? readInclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        readInclude ??= static _ => Task.FromResult<string?>(null);
        var graph = await new IncludeResolver(readInclude).ResolveAsync(filename, source, cancellationToken)
            .ConfigureAwait(false);
        if (graph.HasErrors)
            return new ScriptCompilation([], graph.Diagnostics, 0);

        // Parse every file with its #include lines blanked, so line numbers stay the player's own.
        var originalText = SourceText.From(IncludeScanner.Blank(source, graph.Root.Directives), Encoding.UTF8);
        var originalTree = CSharpSyntaxTree.ParseText(originalText, ParseOptions, filename);
        var includeTrees = graph.Includes
            .Select(include => CSharpSyntaxTree.ParseText(
                SourceText.From(IncludeScanner.Blank(include.Source, include.Directives), Encoding.UTF8),
                ParseOptions,
                include.Path))
            .ToArray();

        var diagnostics = new List<ScriptDiagnostic>();
        foreach (var tree in includeTrees.Prepend(originalTree))
        {
            diagnostics.AddRange(tree.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Select(diagnostic => ConvertDiagnostic(diagnostic, filename)));
        }

        foreach (var tree in includeTrees)
            diagnostics.AddRange(CheckLibrary(tree));

        if (diagnostics.Any(diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error))
            return new ScriptCompilation([], diagnostics, 0);

        var generatedSource = GenerateWrapper(originalText, originalTree.GetCompilationUnitRoot(), filename);
        var generatedTree = CSharpSyntaxTree.ParseText(
            SourceText.From(generatedSource, Encoding.UTF8),
            ParseOptions,
            path: "NullByte.Script.g.cs");

        var compilation = CSharpCompilation.Create(
            $"NullByte.Script.{Guid.NewGuid():D}",
            [generatedTree, .. includeTrees],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: false,
                nullableContextOptions: NullableContextOptions.Enable));

        var trees = new[] { generatedTree }.Concat(includeTrees).ToArray();
        diagnostics.AddRange(ScriptSecurityAnalyzer.Analyze(compilation, trees));
        if (diagnostics.Any(diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error))
            return new ScriptCompilation([], diagnostics, 0);

        cancellationToken.ThrowIfCancellationRequested();
        ScriptRamAnalysis ramAnalysis;
        try
        {
            ramAnalysis = ScriptRamAnalyzer.Analyze(compilation, trees);
        }
        catch (InvalidOperationException exception)
        {
            return new ScriptCompilation([], [new ScriptDiagnostic(
                "NB1010", exception.Message, ScriptDiagnosticSeverity.Error, 0, 0, filename)], 0, []);
        }

        using var assemblyStream = new MemoryStream();
        var emitResult = compilation.Emit(assemblyStream);
        diagnostics.AddRange(emitResult.Diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => ConvertDiagnostic(diagnostic, filename)));

        return emitResult.Success
            ? new ScriptCompilation(assemblyStream.ToArray(), [], ramAnalysis.Total, ramAnalysis.Breakdown)
            : new ScriptCompilation([], diagnostics, 0, ramAnalysis.Breakdown);
    }

    private static string GenerateWrapper(SourceText originalText, CompilationUnitSyntax root, string filename)
    {
        filename = filename.Replace('"', '\'');
        var usings = string.Concat(root.Usings.Select(usingDirective => usingDirective.ToFullString()));
        var statements = string.Concat(root.Members
            .OfType<GlobalStatementSyntax>()
            .Select(statement => statement.ToFullString()));
        if (statements.Length > 0 && statements[^1] is not ('\n' or '\r'))
            statements += Environment.NewLine;

        var declarationMembers = root.Members
            .Where(member => member is not GlobalStatementSyntax)
            .ToArray();
        var declarations = string.Concat(declarationMembers.Select(member => member.ToFullString()));
        // Map declaration diagnostics back to the player's file/line range.
        // (Statements are already mapped exactly by the #line directive below;
        // declaration interleave with statements is approximate, as in legacy.)
        var declarationsDirective = declarationMembers.Length == 0
            ? string.Empty
            : $"#line {originalText.Lines.GetLinePosition(declarationMembers[0].Span.Start).Line + 1} \"{filename}\"" + Environment.NewLine;

        return $$"""
            #nullable enable
            {{usings}}
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using NullByte.ScriptApi;

            public sealed class {{GeneratedTypeName}}
            {
                public async Task Run(IScriptApi nb, string[] args)
                {
            #line 1 "{{filename}}"
            {{statements}}
            #line default
                }
            }

            {{declarationsDirective}}{{declarations}}
            """;
    }

    // A library is usings and type declarations only: no entry point, no nb, nothing that runs.
    private static IEnumerable<ScriptDiagnostic> CheckLibrary(SyntaxTree tree)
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

    private static ScriptDiagnostic ConvertDiagnostic(Diagnostic diagnostic, string filename)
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

    internal const string ScriptTypeName = GeneratedTypeName;
}

internal sealed record ScriptCompilation(
    byte[] Assembly,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    double RamCost,
    IReadOnlyList<ScriptRamCostEntry>? Breakdown = null)
{
    public IReadOnlyList<ScriptRamCostEntry> Breakdown { get; } = Breakdown ?? [];

    public bool Succeeded => Diagnostics.All(diagnostic => diagnostic.Severity != ScriptDiagnosticSeverity.Error);
}
