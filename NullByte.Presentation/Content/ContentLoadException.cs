namespace NullByte.Presentation.Content;

public sealed class ContentLoadException : Exception
{
    public ContentLoadException(string message, string? sourceFile = null)
        : base(message)
    {
        SourceFile = sourceFile;
    }

    public ContentLoadException(string message, Exception innerException, string? sourceFile = null)
        : base(message, innerException)
    {
        SourceFile = sourceFile;
    }

    /// <summary>The content file the failure belongs to, when known.</summary>
    public string? SourceFile { get; }
}
