using NullByte.Core.Gameplay;

namespace NullByte.Presentation.Content;

public enum ContentLoadIssueSeverity
{
    Warning,
    Error
}

public sealed record ContentLoadIssue(
    ContentLoadIssueSeverity Severity,
    string Code,
    string Message,
    string? SourceFile = null,
    string? Section = null,
    string? DefinitionId = null,
    string? JsonPath = null,
    int? Line = null,
    int? Column = null);

/// <summary>
/// Result of loading or validating a content pack. Setup is only present when there
/// are no error issues; warnings still allow loading.
/// </summary>
public sealed record ContentLoadResult(
    GameSetup? Setup,
    IReadOnlyList<ContentLoadIssue> Issues)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == ContentLoadIssueSeverity.Error);
}
