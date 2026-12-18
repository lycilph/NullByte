using NullByte.Content.Network;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

public interface IContentSessionService
{
    event EventHandler? SessionChanged;
    event EventHandler? ProblemsChanged;
    ContentEditorLoadResult LoadResult { get; }
    ContentWorkingCopy WorkingCopy { get; }
    bool HasChanges { get; }
    IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors { get; }
    IReadOnlyList<ContentProblem> Problems => [];
    void OpenPackage(string manifestPath);
}
