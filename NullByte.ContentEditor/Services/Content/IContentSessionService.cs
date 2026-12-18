using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

public interface IContentSessionService
{
    ContentEditorLoadResult LoadResult { get; }
    ContentWorkingCopy WorkingCopy { get; }
}
