namespace NullByte.Infrastructure.ContentEditing;

/// <summary>Identifies the source content set loaded by the editor.</summary>
public sealed record ContentEditorRoot(string Path, string ContentId, string ContentVersion);

/// <summary>One authored file loaded from the source content directory.</summary>
public sealed record ContentFileSnapshot(
    string Key,
    string Path,
    object? Definition,
    string? Error,
    string? SourceContentHash = null)
{
    public bool IsLoaded => Definition is not null && Error is null;
}

/// <summary>Result of loading the v1 content slice. Individual file failures do not invalidate other files.</summary>
public sealed record ContentEditorLoadResult(
    ContentEditorRoot Root,
    IReadOnlyList<ContentFileSnapshot> Files)
{
    public bool HasErrors => Files.Any(file => file.Error is not null);
}
