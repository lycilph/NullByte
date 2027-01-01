using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentJsonSchemaTests
{
    [Fact]
    public void SchemaCatalog_DescribesSectionsFromContentDtos()
    {
        var narrative = Assert.IsType<ContentJsonSchema>(ContentJsonSchemaCatalog.GetSchema("narrative"));
        Assert.Equal(ContentJsonSchemaKind.Object, narrative.Kind);
        Assert.True(narrative.PropertiesByName["entries"].Required);
        Assert.Equal(ContentJsonSchemaKind.Array, narrative.PropertiesByName["entries"].Schema.Kind);
        Assert.True(ContentJsonSchemaCatalog.GetSchema("manifest") is not null);
        Assert.Null(ContentJsonSchemaCatalog.GetSchema("missing"));

        var programs = Assert.IsType<ContentJsonSchema>(ContentJsonSchemaCatalog.GetSchema("programs"));
        var programElement = programs.PropertiesByName["programs"].Schema.ElementSchema;
        var category = Assert.IsType<ContentJsonSchema>(programElement).PropertiesByName["category"].Schema;
        Assert.Equal(ContentJsonSchemaKind.Enum, category.Kind);
        Assert.Contains("network", category.EnumValues);
        Assert.Contains("portOpener", category.EnumValues);
    }

    [Fact]
    public void Validate_UnknownPropertyWrongTypeAndMissingRequired_ReportsPathsAndLocations()
    {
        var document = ContentJsonDocument.Parse(
            """
            {
              "entries": "not-an-array",
              "discoveries": [],
              "dialogues": [],
              "unlocks": []
            }
            """);
        var schema = ContentJsonSchemaCatalog.GetSchema("narrative")!;

        var diagnostics = ContentJsonSchemaValidator.Validate(document, schema, "narrative.json");

        var wrongType = Assert.Single(
            diagnostics,
            diagnostic => diagnostic.JsonPath == "/entries" &&
                diagnostic.Message.Contains("Expected an array", StringComparison.Ordinal));
        Assert.Equal(ContentJsonSchemaValidator.DiagnosticCode, wrongType.Code);
        Assert.Equal("narrative.json", wrongType.SourceFile);
        Assert.Equal(2, wrongType.Line);
        Assert.Equal(14, wrongType.Column);

        var missing = Assert.Single(
            diagnostics,
            diagnostic => diagnostic.JsonPath == "/" &&
                diagnostic.Message.Contains("journalGuideEntries", StringComparison.Ordinal));
        Assert.Equal(1, missing.Line);
        Assert.Equal(1, missing.Column);

        var unknownDocument = ContentJsonDocument.Parse(
            """
            {
              "entries": [],
              "discoveries": [],
              "dialogues": [],
              "unlocks": [],
              "journalGuideEntries": [],
              "unexpected": true
            }
            """);
        var unknownDiagnostics = ContentJsonSchemaValidator.Validate(unknownDocument, schema, "narrative.json");
        var unknown = Assert.Single(unknownDiagnostics);
        Assert.Equal("/unexpected", unknown.JsonPath);
        Assert.Equal(7, unknown.Line);
        Assert.Equal(3, unknown.Column);
    }

    [Fact]
    public void Validate_InvalidEnumValue_ReportsAllowedValuesAndLocation()
    {
        var document = ContentJsonDocument.Parse(
            """
            {
              "programs": [
                {
                  "category": "not-a-category"
                }
              ]
            }
            """);
        var schema = ContentJsonSchemaCatalog.GetSchema("programs")!;

        var diagnostics = ContentJsonSchemaValidator.Validate(document, schema, "programs.json");

        var category = Assert.Single(
            diagnostics,
            diagnostic => diagnostic.JsonPath == "/programs/0/category");
        Assert.Contains("not-a-category", category.Message, StringComparison.Ordinal);
        Assert.Contains("network", category.Message, StringComparison.Ordinal);
        Assert.Equal(4, category.Line);
        Assert.Equal(19, category.Column);
    }

    [Fact]
    public void Validate_CheckedInDocuments_PassSchemaValidation()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);

        foreach (var document in workspace.Documents)
        {
            var sectionKey = ContentJsonSchemaCatalog.GetSectionKeyForDocument(
                document.RelativePath,
                document.SectionKey);
            var schema = ContentJsonSchemaCatalog.GetSchema(sectionKey);
            if (schema is null)
                continue;

            var diagnostics = ContentJsonSchemaValidator.Validate(document.Json, schema, document.RelativePath);
            Assert.Empty(diagnostics);
        }
    }
}
