using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>A session-local draft of one source file.</summary>
public sealed class ContentFileDraft
{
    private readonly HashSet<string> dirtyItemIds = new(StringComparer.Ordinal);

    internal ContentFileDraft(ContentFileSnapshot source)
    {
        Key = source.Key;
        SourcePath = source.Path;
        OriginalDefinition = source.Definition;
        CurrentDefinition = source.Definition;
        SourceContentHash = source.SourceContentHash;
        LoadError = source.Error;
    }

    public string Key { get; }
    public string SourcePath { get; }
    public object? OriginalDefinition { get; private set; }
    public object? CurrentDefinition { get; private set; }
    public string? SourceContentHash { get; private set; }
    public string? LoadError { get; }
    public event EventHandler? DefinitionChanged;
    public bool IsDirty { get; private set; }
    public IReadOnlyCollection<string> DirtyItemIds => dirtyItemIds;

    public void ReplaceDefinition(object definition, string? itemId = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        CurrentDefinition = definition;
        IsDirty = true;
        if (!string.IsNullOrWhiteSpace(itemId))
            dirtyItemIds.Add(itemId);
        DefinitionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MarkItemDirty(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        dirtyItemIds.Add(itemId);
        IsDirty = true;
    }

    /// <summary>Marks the current definition as the new source baseline after a successful disk write.</summary>
    internal void MarkPublished(string sourceContentHash)
    {
        OriginalDefinition = CurrentDefinition;
        SourceContentHash = sourceContentHash;
        dirtyItemIds.Clear();
        IsDirty = false;
    }

    internal void Discard()
    {
        CurrentDefinition = OriginalDefinition;
        dirtyItemIds.Clear();
        IsDirty = false;
        DefinitionChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Mutable session-local working copy of loaded definitions.</summary>
public sealed class ContentWorkingCopy
{
    private readonly Dictionary<string, ContentFileDraft> files;

    public ContentWorkingCopy(ContentEditorLoadResult loadResult)
    {
        ArgumentNullException.ThrowIfNull(loadResult);
        files = loadResult.Files.ToDictionary(file => file.Key, file => new ContentFileDraft(file), StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<string, ContentFileDraft> Files => files;
    public int DirtyFileCount => files.Values.Count(file => file.IsDirty);
    public bool HasChanges => DirtyFileCount > 0;

    public ContentFileDraft GetFile(string key) =>
        files.TryGetValue(key, out var file)
            ? file
            : throw new KeyNotFoundException($"Content file '{key}' is not part of this working copy.");

    public void DiscardFile(string key) => GetFile(key).Discard();

    public void DiscardAll()
    {
        foreach (var file in files.Values)
            file.Discard();
    }
}
