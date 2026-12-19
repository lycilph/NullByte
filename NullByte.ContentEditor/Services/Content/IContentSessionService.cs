using NullByte.Content.Network;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

public interface IContentSessionService
{
    event EventHandler? SessionChanged;
    event EventHandler? ProblemsChanged;
    event EventHandler? OutputChanged
    {
        add { }
        remove { }
    }
    IReadOnlyList<ContentFactVocabularyEntry> FactVocabulary => [];
    ContentEditorLoadResult LoadResult { get; }
    ContentWorkingCopy WorkingCopy { get; }
    bool HasChanges { get; }
    IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors { get; }
    IReadOnlyList<ContentProblem> Problems => [];
    IReadOnlyList<ContentOutputEntry> OutputEntries => [];
    int ValidationRevision => 0;
    void OpenPackage(string manifestPath);

    ContentPublishResult Publish(int acknowledgedValidationRevision) =>
        throw new NotSupportedException("This content session does not support publishing.");
}
