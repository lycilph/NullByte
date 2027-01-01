namespace NullByte.Presentation.ContentEditor;

public enum ContentDiagnosticSeverity
{
    Info,
    Warning,
    Error
}

public sealed record ContentDiagnostic(
    ContentDiagnosticSeverity Severity,
    string Code,
    string Message,
    string? SourceFile = null,
    string? ContentTypeId = null,
    string? DefinitionId = null,
    string? JsonPath = null,
    int? Line = null,
    int? Column = null)
{
    public string Location => Line is { } line
        ? Column is { } column
            ? $"{line}:{column}"
            : line.ToString()
        : string.Empty;

    public bool IsError => Severity == ContentDiagnosticSeverity.Error;

    public bool IsWarning => Severity == ContentDiagnosticSeverity.Warning;

    public bool IsInfo => Severity == ContentDiagnosticSeverity.Info;
}
