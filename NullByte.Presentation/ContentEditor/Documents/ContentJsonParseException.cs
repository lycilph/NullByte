namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonParseException : Exception
{
    public ContentJsonParseException(string message, string jsonPath, int line, int column)
        : base(message)
    {
        JsonPath = jsonPath;
        Line = line;
        Column = column;
    }

    public string JsonPath { get; }

    public int Line { get; }

    public int Column { get; }
}
