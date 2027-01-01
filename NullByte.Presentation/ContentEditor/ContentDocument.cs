using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor;

public sealed class ContentDocument
{
    private string savedText;

    public ContentDocument(string relativePath, ContentJsonDocument json, string? sectionKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        ArgumentNullException.ThrowIfNull(json);

        RelativePath = relativePath;
        Json = json;
        SectionKey = sectionKey;
        savedText = json.Serialize();
    }

    public string RelativePath { get; }

    public string? SectionKey { get; }

    public ContentJsonDocument Json { get; private set; }

    public ContentJsonNode Root => Json.Root;

    public bool IsDirty => !string.Equals(Serialize(), savedText, StringComparison.Ordinal);

    public static ContentDocument Parse(string relativePath, string sourceText, string? sectionKey = null)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        return new ContentDocument(relativePath, ContentJsonDocument.Parse(sourceText), sectionKey);
    }

    public string Serialize() => Json.Serialize();

    public void ReplaceJson(ContentJsonDocument json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Json = json;
    }

    public void MarkSaved()
    {
        savedText = Serialize();
    }
}
