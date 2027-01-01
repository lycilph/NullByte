using NullByte.Presentation.ContentEditor.Documents;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Schema;

public static class ContentJsonSchemaValidator
{
    public const string DiagnosticCode = "content.schema";

    public static IReadOnlyList<ContentDiagnostic> Validate(
        ContentJsonDocument document,
        ContentJsonSchema? schema,
        string sourceFile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sourceFile);
        if (schema is null)
            return [];

        var diagnostics = new List<ContentDiagnostic>();
        ValidateNode(document.Root, schema, string.Empty, sourceFile, diagnostics, allowsNull: false);
        return diagnostics;
    }

    private static void ValidateNode(
        ContentJsonNode node,
        ContentJsonSchema schema,
        string path,
        string sourceFile,
        List<ContentDiagnostic> diagnostics,
        bool allowsNull)
    {
        if (node is ContentJsonScalar { Kind: ContentJsonNodeKind.Null })
        {
            if (!allowsNull)
                AddError(diagnostics, $"Null is not allowed at '{DisplayPath(path)}'.", sourceFile, path, node);
            return;
        }

        switch (schema.Kind)
        {
            case ContentJsonSchemaKind.Any:
                return;

            case ContentJsonSchemaKind.String:
                if (node is not ContentJsonScalar { Kind: ContentJsonNodeKind.String })
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                return;

            case ContentJsonSchemaKind.Number:
                if (node is not ContentJsonScalar { Kind: ContentJsonNodeKind.Number })
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                return;

            case ContentJsonSchemaKind.Integer:
                if (node is not ContentJsonScalar { Kind: ContentJsonNodeKind.Number } numeric ||
                    !long.TryParse(numeric.RawText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                {
                    AddError(
                        diagnostics,
                        $"Expected an integer at '{DisplayPath(path)}'.",
                        sourceFile,
                        path,
                        node);
                }
                return;

            case ContentJsonSchemaKind.Boolean:
                if (node is not ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean })
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                return;

            case ContentJsonSchemaKind.Enum:
                if (node is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } enumScalar)
                {
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                    return;
                }
                var value = enumScalar.StringValue ?? string.Empty;
                if (!schema.EnumValues.Contains(value, StringComparer.Ordinal))
                {
                    AddError(
                        diagnostics,
                        $"Value '{value}' is not allowed at '{DisplayPath(path)}'. Expected one of: {string.Join(", ", schema.EnumValues)}.",
                        sourceFile,
                        path,
                        node);
                }
                return;

            case ContentJsonSchemaKind.Array:
                if (node is not ContentJsonArray array)
                {
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                    return;
                }
                for (var index = 0; index < array.Items.Count; index++)
                {
                    var item = array.Items[index];
                    ValidateNode(
                        item.Value,
                        schema.ElementSchema ?? new ContentJsonSchema { Kind = ContentJsonSchemaKind.Any },
                        ContentJsonPath.Index(path, index),
                        sourceFile,
                        diagnostics,
                        allowsNull: false);
                }
                return;

            case ContentJsonSchemaKind.Object:
                if (node is not ContentJsonObject obj)
                {
                    AddTypeError(diagnostics, node, schema, path, sourceFile);
                    return;
                }
                var present = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in obj.Properties)
                {
                    var childPath = ContentJsonPath.Property(path, property.Name);
                    if (schema.PropertiesByName.TryGetValue(property.Name, out var known))
                    {
                        present.Add(property.Name);
                        ValidatePropertyValue(
                            property,
                            known,
                            childPath,
                            sourceFile,
                            diagnostics);
                    }
                    else if (schema.AdditionalPropertiesSchema is not null)
                    {
                        ValidatePropertyValue(
                            property,
                            new ContentJsonPropertySchema(
                                property.Name,
                                schema.AdditionalPropertiesSchema,
                                Required: false,
                                AllowsNull: false),
                            childPath,
                            sourceFile,
                            diagnostics);
                    }
                    else
                    {
                        AddError(
                            diagnostics,
                            $"Property '{property.Name}' is not allowed at '{DisplayPath(path)}'.",
                            sourceFile,
                            childPath,
                            property.Line,
                            property.Column);
                    }
                }
                foreach (var required in schema.Properties.Where(property => property.Required))
                {
                    if (!present.Contains(required.Name))
                    {
                        AddError(
                            diagnostics,
                            $"Required property '{required.Name}' is missing at '{DisplayPath(path)}'.",
                            sourceFile,
                            path,
                            node.Line,
                            node.Column);
                    }
                }
                return;
        }
    }

    private static void ValidatePropertyValue(
        ContentJsonProperty property,
        ContentJsonPropertySchema propertySchema,
        string path,
        string sourceFile,
        List<ContentDiagnostic> diagnostics)
    {
        if (property.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.Null } nullNode)
        {
            if (!propertySchema.AllowsNull)
            {
                AddError(
                    diagnostics,
                    $"Property '{property.Name}' cannot be null at '{DisplayPath(path)}'.",
                    sourceFile,
                    path,
                    nullNode.Line > 0 ? nullNode.Line : property.Line,
                    nullNode.Column > 0 ? nullNode.Column : property.Column);
            }
            return;
        }

        ValidateNode(
            property.Value,
            propertySchema.Schema,
            path,
            sourceFile,
            diagnostics,
            propertySchema.AllowsNull);
    }

    private static void AddTypeError(
        List<ContentDiagnostic> diagnostics,
        ContentJsonNode node,
        ContentJsonSchema schema,
        string path,
        string sourceFile)
    {
        var expected = schema.Kind switch
        {
            ContentJsonSchemaKind.String => "a string",
            ContentJsonSchemaKind.Number => "a number",
            ContentJsonSchemaKind.Boolean => "a boolean",
            ContentJsonSchemaKind.Enum => "a valid enum string",
            ContentJsonSchemaKind.Array => "an array",
            ContentJsonSchemaKind.Object => "an object",
            _ => schema.Kind.ToString()
        };
        AddError(
            diagnostics,
            $"Expected {expected} at '{DisplayPath(path)}' but found {Describe(node)}.",
            sourceFile,
            path,
            node);
    }

    private static void AddError(
        List<ContentDiagnostic> diagnostics,
        string message,
        string sourceFile,
        string path,
        ContentJsonNode node) =>
        AddError(
            diagnostics,
            message,
            sourceFile,
            path,
            node.Line > 0 ? node.Line : null,
            node.Column > 0 ? node.Column : null);

    private static void AddError(
        List<ContentDiagnostic> diagnostics,
        string message,
        string sourceFile,
        string path,
        int? line,
        int? column)
    {
        diagnostics.Add(new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            DiagnosticCode,
            message,
            SourceFile: sourceFile,
            JsonPath: string.IsNullOrEmpty(path) ? "/" : path,
            Line: line is > 0 ? line : null,
            Column: column is > 0 ? column : null));
    }

    private static string Describe(ContentJsonNode node) => node.Kind switch
    {
        ContentJsonNodeKind.Object => "an object",
        ContentJsonNodeKind.Array => "an array",
        ContentJsonNodeKind.String => "a string",
        ContentJsonNodeKind.Number => "a number",
        ContentJsonNodeKind.Boolean => "a boolean",
        ContentJsonNodeKind.Null => "null",
        _ => node.Kind.ToString()
    };

    private static string DisplayPath(string path) => string.IsNullOrEmpty(path) ? "/" : path;
}
