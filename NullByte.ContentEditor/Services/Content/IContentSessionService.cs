using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

public interface IContentSessionService
{
    event EventHandler? SessionChanged;
    ContentEditorLoadResult LoadResult { get; }
    ContentWorkingCopy WorkingCopy { get; }
    bool HasChanges { get; }
    void OpenPackage(string manifestPath);
}
