namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonDocument
{
    internal ContentJsonDocument(
        ContentJsonNode root,
        IReadOnlyList<string> leadingComments,
        IReadOnlyList<string> trailingComments)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        LeadingComments = leadingComments.ToArray();
        TrailingComments = trailingComments.ToArray();
    }

    public ContentJsonNode Root { get; }

    public IReadOnlyList<string> LeadingComments { get; }

    public IReadOnlyList<string> TrailingComments { get; }

    public static ContentJsonDocument Parse(string json) => ContentJsonParser.Parse(json);

    public string Serialize() => ContentJsonSerializer.Serialize(this);
}
