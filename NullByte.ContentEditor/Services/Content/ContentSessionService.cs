using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>Owns the loaded content session and its in-memory working copy.</summary>
public sealed class ContentSessionService : IContentSessionService
{
    public ContentSessionService(ContentEditorStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        LoadResult = store.Load();
        WorkingCopy = new ContentWorkingCopy(LoadResult);
    }

    public ContentEditorLoadResult LoadResult { get; }
    public ContentWorkingCopy WorkingCopy { get; }
}
