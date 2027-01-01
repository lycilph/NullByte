using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentDocumentTests
{
    [Fact]
    public void MarkSaved_TracksDirtyStateFromBackingDocument()
    {
        var document = ContentDocument.Parse(
            "sample.json",
            """
            {
              // comment
              "value": 1
            }
            """);
        var root = Assert.IsType<ContentJsonObject>(document.Root);

        Assert.False(document.IsDirty);

        root.Set("value", ContentJsonScalar.FromNumber(2));
        Assert.True(document.IsDirty);
        Assert.Contains("// comment", document.Serialize(), StringComparison.Ordinal);

        document.MarkSaved();
        Assert.False(document.IsDirty);

        root.Set("value", ContentJsonScalar.FromNumber(3));
        Assert.True(document.IsDirty);
    }
}
