using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

internal sealed record ScriptCompilation(byte[]? Assembly, ImmutableArray<ScriptDiagnostic> Diagnostics);

/// <summary>
/// Compiles top-level C# script source into an in-memory assembly with a generated async entry point
/// that receives the script-facing <c>nb</c> API.
/// </summary>
internal static class ScriptCompiler
{
    internal const string ScriptTypeName = "NullByteScript";

    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new(() =>
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trustedAssemblies)
        {
            foreach (var path in trustedAssemblies.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    paths.Add(path);
            }
        }

        var scriptApiPath = typeof(IScriptApi).Assembly.Location;
        if (!string.IsNullOrWhiteSpace(scriptApiPath) && File.Exists(scriptApiPath))
            paths.Add(scriptApiPath);

        return paths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    });

    private static readonly CSharpParseOptions ParseOptions =
        CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions =
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            optimizationLevel: OptimizationLevel.Debug,
            nullableContextOptions: NullableContextOptions.Disable,
            concurrentBuild: true);

    public static ScriptCompilation Compile(string source, string fileName)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(fileName);

        var syntaxTree = CSharpSyntaxTree.ParseText(source, ParseOptions, path: fileName);
        var root = syntaxTree.GetCompilationUnitRoot();
        var generated = GenerateSource(source, root, syntaxTree, fileName);

        var compilation = CSharpCompilation.Create(
            $"NullByteScript_{Guid.NewGuid():N}",
            [CSharpSyntaxTree.ParseText(generated, ParseOptions, path: fileName + ".generated.cs")],
            References.Value,
            CompilationOptions);

        using var stream = new MemoryStream();
        EmitResult emitResult = compilation.Emit(stream);
        if (!emitResult.Success)
            return new ScriptCompilation(null, CollectErrors(emitResult.Diagnostics));

        return new ScriptCompilation(stream.ToArray(), []);
    }

    private static string GenerateSource(string source, CompilationUnitSyntax root, SyntaxTree tree, string fileName)
    {
        var builder = new StringBuilder();
        var escapedFileName = EscapeFileName(fileName);

        var lastUsing = root.Usings.LastOrDefault();
        var usingPrefixEnd = lastUsing?.Span.End ?? 0;
        var bodyStart = lastUsing?.FullSpan.End ?? 0;

        var declaration = root.Members.FirstOrDefault(member => member is not GlobalStatementSyntax);
        var bodyEnd = declaration?.FullSpan.Start ?? source.Length;
        if (bodyEnd < bodyStart)
            bodyEnd = bodyStart;

        var bodyLine = LineOf(tree, bodyStart);
        var body = source[bodyStart..bodyEnd];

        builder.AppendLine($"#line 1 \"{escapedFileName}\"");
        if (usingPrefixEnd > 0)
        {
            builder.Append(source, 0, usingPrefixEnd);
            builder.AppendLine();
        }

        builder.AppendLine("using System;");
        builder.AppendLine("using System.Collections.Generic;");
        builder.AppendLine("using System.Linq;");
        builder.AppendLine("using System.Threading;");
        builder.AppendLine("using System.Threading.Tasks;");
        builder.AppendLine("using NullByte.ScriptApi;");
        builder.AppendLine("#pragma warning disable CS1998");
        builder.AppendLine($"public sealed class {ScriptTypeName}");
        builder.AppendLine("{");
        builder.AppendLine("    public static async Task Run(IScriptApi nb)");
        builder.AppendLine("    {");
        builder.AppendLine($"#line {bodyLine} \"{escapedFileName}\"");
        builder.Append(body);
        if (body.Length == 0 || body[^1] is not ('\n' or '\r'))
            builder.AppendLine();
        builder.AppendLine("#line hidden");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        builder.AppendLine("#pragma warning restore CS1998");

        if (declaration is not null)
        {
            var declarationLine = LineOf(tree, declaration.FullSpan.Start);
            builder.AppendLine($"#line {declarationLine} \"{escapedFileName}\"");
            builder.Append(source, declaration.FullSpan.Start, source.Length - declaration.FullSpan.Start);
        }

        return builder.ToString();
    }

    private static int LineOf(SyntaxTree tree, int position) =>
        tree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0)).StartLinePosition.Line + 1;

    private static string EscapeFileName(string fileName) =>
        fileName.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

    private static ImmutableArray<ScriptDiagnostic> CollectErrors(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic =>
            {
                var lineSpan = diagnostic.Location.GetMappedLineSpan();
                return new ScriptDiagnostic(
                    diagnostic.Id,
                    diagnostic.GetMessage(),
                    lineSpan.StartLinePosition.Line + 1,
                    lineSpan.StartLinePosition.Character + 1);
            })
            .ToImmutableArray();
}

internal static class ScriptAssemblyLoader
{
    public static async Task RunAsync(byte[] assemblyBytes, IScriptApi api)
    {
        var loadContext = new ScriptLoadContext();
        try
        {
            using var stream = new MemoryStream(assemblyBytes, writable: false);
            var assembly = loadContext.LoadFromStream(stream);
            var scriptType = assembly.GetType(ScriptCompiler.ScriptTypeName)
                ?? throw new InvalidOperationException("The compiled script does not contain its entry point type.");
            var runMethod = scriptType.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)
                ?? throw new InvalidOperationException("The compiled script does not contain its entry point method.");
            var execution = runMethod.Invoke(null, [api]) as Task
                ?? throw new InvalidOperationException("The compiled script entry point did not return a Task.");
            await execution.ConfigureAwait(false);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private sealed class ScriptLoadContext()
        : AssemblyLoadContext($"NullByte.Script.{Guid.NewGuid():N}", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var apiAssembly = typeof(IScriptApi).Assembly;
            return AssemblyName.ReferenceMatchesDefinition(assemblyName, apiAssembly.GetName())
                ? apiAssembly
                : null;
        }
    }
}
