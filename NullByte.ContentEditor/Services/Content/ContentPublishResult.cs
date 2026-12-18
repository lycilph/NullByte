namespace NullByte.ContentEditor.Services.Content;

public enum ContentPublishFileStatus
{
    Published,
    BlockedByErrors,
    WarningAcknowledgementRequired,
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
        file.Status is ContentPublishFileStatus.BlockedByErrors or ContentPublishFileStatus.WarningAcknowledgementRequired);
    public int FailedCount => Files.Count(file => file.Status == ContentPublishFileStatus.Failed);
}
