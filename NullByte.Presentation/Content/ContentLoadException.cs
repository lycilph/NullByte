namespace NullByte.Presentation.Content;

public sealed class ContentLoadException : Exception
{
    public ContentLoadException(
        string message,
        string? sourceFile = null,
        string? code = null,
        string? definitionId = null,
        string? jsonPath = null,
        int? line = null,
        int? column = null)
        : base(message)
    {
        SourceFile = sourceFile;
        Code = code;
        DefinitionId = definitionId;
        JsonPath = jsonPath;
        Line = line;
        Column = column;
    }

    public ContentLoadException(
        string message,
        Exception innerException,
        string? sourceFile = null,
        string? code = null,
        string? definitionId = null,
        string? jsonPath = null,
        int? line = null,
        int? column = null)
        : base(message, innerException)
    {
        SourceFile = sourceFile;
        Code = code;
        DefinitionId = definitionId;
        JsonPath = jsonPath;
        Line = line;
        Column = column;
    }

    /// <summary>The content file the failure belongs to, when known.</summary>
    public string? SourceFile { get; }

    public string? Code { get; }

    public string? DefinitionId { get; }

    public string? JsonPath { get; }

    public int? Line { get; }

    public int? Column { get; }
}
