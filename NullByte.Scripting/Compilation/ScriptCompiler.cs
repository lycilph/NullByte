using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Compiles top-level C# script statements into an in-memory assembly.
/// </summary>
internal sealed class ScriptCompiler
{
    private const string GeneratedTypeName = "__NullByteScript";

    private static readonly string[] AllowedPlatformAssemblies =
    [
        "System.Private.CoreLib.dll",
        "System.Runtime.dll",
        "System.Runtime.Extensionb.dll",
        "System.Collections.dll",
        "System.Linq.dll",
        "System.Text.dll",
        "System.Threading.dll",
        "System.Threading.Tasks.dll",
        "netstandard.dll"
    ];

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

    public ScriptCompilation Compile(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var sourceTree = CSharpSyntaxTree.ParseText(
            source,
            new CSharpParseOptions(LanguageVersion.Latest),
            path: "script.cs");
        var sourceRoot = sourceTree.GetCompilationUnitRoot();

        var usings = string.Concat(sourceRoot.Usings.Select(usingDirective => usingDirective.ToFullString()));
        var statements = string.Concat(sourceRoot.Members
            .OfType<GlobalStatementSyntax>()
            .Select(statement => statement.ToFullString()));
        if (statements.Length > 0 && statements[^1] is not ('\n' or '\r'))
            statements += Environment.NewLine;

        var declarations = string.Concat(sourceRoot.Members
            .Where(member => member is not GlobalStatementSyntax)
            .Select(member => member.ToFullString()));

        var generatedSource = $$"""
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
                public async Task Run(IScriptApi nb)
                {
            #line 1 "script.cs"
            {{statements}}
            #line default
                }
            }

            {{declarations}}
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(
            generatedSource,
            new CSharpParseOptions(LanguageVersion.Latest),
            path: "NullByte.Script.g.cs");

        var compilation = CSharpCompilation.Create(
            $"NullByte.Script.{Guid.NewGuid():N}",
            [syntaxTree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: false,
                nullableContextOptions: NullableContextOptions.Enable));

        using var assemblyStream = new MemoryStream();
        var emitResult = compilation.Emit(assemblyStream);
        var diagnostics = emitResult.Diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToArray();

        return emitResult.Success
            ? new ScriptCompilation(assemblyStream.ToArray(), [])
            : new ScriptCompilation([], diagnostics);
    }

    internal const string ScriptTypeName = GeneratedTypeName;
}

internal sealed record ScriptCompilation(byte[] Assembly, IReadOnlyList<string> Diagnostics)
{
    public bool Succeeded => Diagnostics.Count == 0;
}
