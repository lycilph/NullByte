namespace NullByte.Core.Scripting;

/// <summary>
/// Captures all included files needed by a script from the document's origin
/// server. Implementations must read the game VFS through the Core query
/// boundary and return plain source snapshots for background language analysis.
/// </summary>
public interface IScriptSourceSnapshotProvider
{
    Task<IReadOnlyList<ScriptSourceFile>> GetIncludedSourcesAsync(
        Guid originServerId,
        string fileName,
        string sourceText,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);
}
