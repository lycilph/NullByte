namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonArrayItem
{
    public ContentJsonArrayItem(ContentJsonNode value, IReadOnlyList<string>? leadingComments = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
        LeadingComments = leadingComments?.ToArray() ?? [];
    }

    public ContentJsonNode Value { get; set; }

    public IReadOnlyList<string> LeadingComments { get; }

    public int Line { get; internal set; }

    public int Column { get; internal set; }

    internal ContentJsonArrayItem Clone() =>
        new(Value.Clone(), [.. LeadingComments]);
}
