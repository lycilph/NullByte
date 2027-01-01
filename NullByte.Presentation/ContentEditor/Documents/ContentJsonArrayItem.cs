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

    internal ContentJsonArrayItem Clone() =>
        new(Value.Clone(), [.. LeadingComments]);
}
