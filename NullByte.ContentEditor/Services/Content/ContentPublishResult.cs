namespace NullByte.ContentEditor.Services.Content;

public enum ContentPublishFileStatus
{
    Published,
    BlockedByErrors,
    WarningAcknowledgementRequired,
    Conflict,
    Failed
}

public sealed record ContentPublishFileResult(
    string FileKey,
    string FilePath,
    ContentPublishFileStatus Status,
    string Message);

public sealed record ContentPublishResult(
    int ValidationRevision,
    IReadOnlyList<ContentPublishFileResult> Files)
{
    public int PublishedCount => Files.Count(file => file.Status == ContentPublishFileStatus.Published);
    public int BlockedCount => Files.Count(file =>
        file.Status is ContentPublishFileStatus.BlockedByErrors or
            ContentPublishFileStatus.WarningAcknowledgementRequired or ContentPublishFileStatus.Conflict);
    public int FailedCount => Files.Count(file => file.Status == ContentPublishFileStatus.Failed);
}

/// <summary>A chronological operation-log entry; distinct from actionable validation problems.</summary>
public sealed record ContentOutputEntry(DateTimeOffset Timestamp, string Category, string Message);
