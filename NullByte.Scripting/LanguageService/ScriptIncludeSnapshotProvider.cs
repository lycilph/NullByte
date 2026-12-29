using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Language;

/// <summary>
/// Captures the recursive include graph for an editor buffer. Only files reachable
/// from the primary buffer's include directives are requested; open editor buffers
/// override disk contents for the matching normalized path.
/// </summary>
public sealed class ScriptIncludeSnapshotProvider
{
    public async Task<IReadOnlyList<ScriptSourceFile>> GetIncludedSourcesAsync(
        string fileName,
        string sourceText,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        Func<string, CancellationToken, Task<string?>> readFileAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(openDocuments);
        ArgumentNullException.ThrowIfNull(readFileAsync);

        if (!ScriptPath.TryNormalizeFile(fileName, out var normalizedFile, out var pathError))
            throw new ArgumentException($"Invalid script path '{fileName}': {pathError}", nameof(fileName));

        var diagnostics = new List<ScriptDiagnostic>();
        var rootDirectives = ScriptIncludeScanner.Scan(sourceText, normalizedFile, diagnostics);
        if (rootDirectives.Count == 0)
            return [];

        var openSources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in openDocuments)
        {
            if (ScriptPath.TryNormalizeFile(document.Path, out var normalizedPath, out _)
                && !string.Equals(normalizedPath, normalizedFile, StringComparison.Ordinal))
            {
                openSources[normalizedPath] = document.SourceText;
            }
        }

        async Task<string?> ReadIncludeAsync(string path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (openSources.TryGetValue(path, out var openSource))
                return openSource;

            return await readFileAsync(path, cancellationToken).ConfigureAwait(false);
        }

        var graph = await new ScriptIncludeResolver(ReadIncludeAsync)
            .ResolveAsync(normalizedFile, sourceText, cancellationToken)
            .ConfigureAwait(false);
        return graph.Includes
            .Select(include => new ScriptSourceFile(include.Path, include.Source))
            .ToArray();
    }
}
