using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.IO;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentJsonDocumentTests
{
    [Fact]
    public void Parse_PreservesCommentsPropertyOrderAndRawScalars()
    {
        var document = ContentJsonDocument.Parse(
            """
            {
              // first property
              "b": 1.750,
              /* block comment */
              "a": "x\u003cy",
              "nested": {
                "z": true,
                "unknownSchemaProperty": null
              }
            }
            // trailing
            """);

        var root = Assert.IsType<ContentJsonObject>(document.Root);
        Assert.Equal(["b", "a", "nested"], root.Properties.Select(property => property.Name));
        Assert.Equal(["// first property"], root.FindProperty("b")!.LeadingComments);
        Assert.Equal(["/* block comment */"], root.FindProperty("a")!.LeadingComments);
        Assert.Equal("1.750", Assert.IsType<ContentJsonScalar>(root.Get("b")).RawText);
        Assert.Equal("\"x\\u003cy\"", Assert.IsType<ContentJsonScalar>(root.Get("a")).RawText);
        Assert.Equal("x<y", Assert.IsType<ContentJsonScalar>(root.Get("a")).StringValue);
        Assert.Equal(["// trailing"], document.TrailingComments);

        var nested = Assert.IsType<ContentJsonObject>(root.Get("nested"));
        Assert.Equal(["z", "unknownSchemaProperty"], nested.Properties.Select(property => property.Name));

        var serialized = document.Serialize();
        Assert.Contains("// first property", serialized, StringComparison.Ordinal);
        Assert.Contains("/* block comment */", serialized, StringComparison.Ordinal);
        Assert.Contains("\"b\": 1.750", serialized, StringComparison.Ordinal);
        Assert.Contains("\"x\\u003cy\"", serialized, StringComparison.Ordinal);
        Assert.Contains("// trailing", serialized, StringComparison.Ordinal);
        Assert.True(
            serialized.IndexOf("\"b\"", StringComparison.Ordinal) <
            serialized.IndexOf("\"a\"", StringComparison.Ordinal));
        Assert.Equal(serialized, ContentJsonDocument.Parse(serialized).Serialize());
    }

    [Fact]
    public void Parse_AllCheckedInContentFiles_SerializesDeterministically()
    {
        var files = Directory.EnumerateFiles(
            ContentLoader.DefaultDirectory,
            "*.json",
            SearchOption.AllDirectories).ToArray();
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var document = ContentJsonDocument.Parse(File.ReadAllText(file));
            var first = document.Serialize();
            var second = ContentJsonDocument.Parse(first).Serialize();

            Assert.Equal(first, second);
        }
    }

    [Theory]
    [InlineData("", "", 1, 1)]
    [InlineData("{\"a\": 1,}", "", 1, 9)]
    [InlineData("{\n  \"a\": 1,\n  \"a\": 2\n}", "/a", 3, 3)]
    [InlineData("{\"a\": \"x}", "/a", 1, 7)]
    [InlineData("{\"a\": 1.}", "/a", 1, 7)]
    [InlineData("{\"a\": /* unterminated", "/a", 1, 7)]
    public void Parse_InvalidJson_ReportsPathLineAndColumn(
        string json,
        string expectedPath,
        int expectedLine,
        int expectedColumn)
    {
        var exception = Assert.Throws<ContentJsonParseException>(() => ContentJsonDocument.Parse(json));

        Assert.Equal(expectedPath, exception.JsonPath);
        Assert.Equal(expectedLine, exception.Line);
        Assert.Equal(expectedColumn, exception.Column);
    }

    [Fact]
    public void Edit_ReplacesScalarAndPreservesSiblingData()
    {
        var document = ContentJsonDocument.Parse(
            """
            {
              // keep me
              "name": "old",
              "unchanged": { "x": 1 },
              "unknownValid": "keep"
            }
            """);
        var root = Assert.IsType<ContentJsonObject>(document.Root);

        root.FindProperty("name")!.Value = ContentJsonScalar.FromString("new");
        root.Add("added", ContentJsonScalar.FromNumber(42));

        var serialized = document.Serialize();
        Assert.Contains("// keep me", serialized, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"new\"", serialized, StringComparison.Ordinal);
        Assert.Contains("\"unknownValid\": \"keep\"", serialized, StringComparison.Ordinal);
        Assert.Contains("\"added\": 42", serialized, StringComparison.Ordinal);

        var reparsed = Assert.IsType<ContentJsonObject>(ContentJsonDocument.Parse(serialized).Root);
        Assert.Equal(["name", "unchanged", "unknownValid", "added"], reparsed.Properties.Select(p => p.Name));
        Assert.Equal(["// keep me"], reparsed.FindProperty("name")!.LeadingComments);
    }

    [Fact]
    public void Clone_DeepCopiesNodes()
    {
        var original = Assert.IsType<ContentJsonObject>(
            ContentJsonDocument.Parse("{\"name\": \"old\", \"nested\": {\"x\": 1}}").Root);

        var clone = original.Clone();
        clone.FindProperty("name")!.Value = ContentJsonScalar.FromString("new");
        var nested = Assert.IsType<ContentJsonObject>(clone.Get("nested"));
        nested.Set("x", ContentJsonScalar.FromNumber(2));
        clone.Add("extra", ContentJsonScalar.FromBoolean(true));

        Assert.Equal("old", Assert.IsType<ContentJsonScalar>(original.Get("name")).StringValue);
        Assert.Equal("1", Assert.IsType<ContentJsonScalar>(Assert.IsType<ContentJsonObject>(original.Get("nested")).Get("x")).RawText);
        Assert.Null(original.Get("extra"));
    }
}
