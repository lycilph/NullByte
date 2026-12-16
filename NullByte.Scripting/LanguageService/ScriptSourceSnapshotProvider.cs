using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.LanguageService;

/// <summary>
/// Captures the recursive include graph for an editor buffer. Open editor
/// buffers override disk contents; remaining files are read through typed
/// game queries, never by accessing Domain or the VFS directly.
/// </summary>
public sealed class ScriptSourceSnapshotProvider(IGameSession session) : IScriptSourceSnapshotProvider
{
    public async Task<IReadOnlyList<ScriptSourceFile>> GetIncludedSourcesAsync(
        Guid originServerId,
        string fileName,
        string sourceText,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (originServerId == Guid.Empty)
            throw new ArgumentException("A valid origin server ID is required.", nameof(originServerId));
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(openDocuments);

        if (!ScriptPath.TryNormalizeFile(fileName, out var normalizedFile, out var pathError))
            throw new ArgumentException($"Invalid script path '{fileName}': {pathError}", nameof(fileName));

        var rootDiagnostics = new List<ScriptDiagnostic>();
        var rootDirectives = ScriptIncludeScanner.Scan(sourceText, normalizedFile, rootDiagnostics);
        if (rootDirectives.Count == 0)
            return [];

        var game = session.Current;
        if (game is not IGameQueries queries)
            throw new InvalidOperationException("The active game runtime does not provide typed queries.");

        var details = await queries.QueryAsync(
            new GetServerDetailsQuery(originServerId),
            cancellationToken).ConfigureAwait(false);
        if (details is null)
            throw new InvalidOperationException($"The script's origin server '{originServerId}' is no longer available.");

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

            var file = await queries.QueryAsync(
                new GetFileContentQuery(details.Id, path),
                cancellationToken).ConfigureAwait(false);
            return file?.Content;
        }

        var graph = await new ScriptIncludeResolver(ReadIncludeAsync)
            .ResolveAsync(normalizedFile, sourceText, cancellationToken)
            .ConfigureAwait(false);

        if (!ReferenceEquals(game, session.Current))
            throw new InvalidOperationException("The active game session changed while included sources were being captured.");

        return graph.Includes
            .Select(include => new ScriptSourceFile(include.Path, include.Source))
            .ToArray();
    }
}
