using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// The single Roslyn environment used by both script compilation and editor
/// language services. Keep references and compiler options here to prevent
/// IntelliSense from describing a different language than the game executes.
/// </summary>
internal static class ScriptCompilationEnvironment
{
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

    public static CSharpParseOptions ParseOptions { get; } = new(
        languageVersion: LanguageVersion.Latest,
        documentationMode: DocumentationMode.Parse,
        kind: SourceCodeKind.Regular);

    public static CSharpCompilationOptions CompilationOptions { get; } = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        allowUnsafe: false,
        nullableContextOptions: NullableContextOptions.Enable);

    public static IReadOnlyList<MetadataReference> MetadataReferences { get; } = CreateReferences();

    private static IReadOnlyList<MetadataReference> CreateReferences()
    {
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string
            ?? throw new InvalidOperationException("The trusted platform assemblies could not be determined.");

        var scriptApiAssemblyPath = typeof(IScriptApi).Assembly.Location;
        var scriptApiDocumentationPath = Path.ChangeExtension(scriptApiAssemblyPath, ".xml");
        var scriptApiDocumentation = File.Exists(scriptApiDocumentationPath)
            ? XmlDocumentationProvider.CreateFromFile(scriptApiDocumentationPath)
            : null;
        var scriptApiReference = MetadataReference.CreateFromFile(
            scriptApiAssemblyPath,
            documentation: scriptApiDocumentation);

        return platformAssemblies
            .Split(Path.PathSeparator)
            .Where(path => AllowedPlatformAssemblies.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => MetadataReference.CreateFromFile(path))
            .Append(scriptApiReference)
            .ToArray();
    }
}
