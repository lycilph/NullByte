using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>Creates schema-default definition objects over the lossless JSON document model.</summary>
public static class ContentNodeFactory
{
    public static ContentJsonObject CreateDefinitionNode(
        ContentTypeRegistration registration,
        string identity,
        ContentJsonSchema? definitionSchema)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(identity);

        var node = new ContentJsonObject();
        if (definitionSchema is null)
        {
            node.Add(registration.IdentityProperty!, ContentJsonScalar.FromString(identity));
            if (!string.IsNullOrWhiteSpace(registration.TitleProperty) &&
                !string.Equals(registration.TitleProperty, registration.IdentityProperty, StringComparison.Ordinal))
            {
                node.Add(registration.TitleProperty, ContentJsonScalar.FromString($"New {registration.DisplayName}"));
            }
            return node;
        }

        foreach (var property in definitionSchema.Properties)
        {
            ContentJsonNode value;
            if (string.Equals(property.Name, registration.IdentityProperty, StringComparison.Ordinal))
            {
                value = ContentJsonScalar.FromString(identity);
            }
            else if (!string.IsNullOrWhiteSpace(registration.TitleProperty) &&
                string.Equals(property.Name, registration.TitleProperty, StringComparison.Ordinal) &&
                !string.Equals(registration.TitleProperty, registration.IdentityProperty, StringComparison.Ordinal) &&
                property.Schema.Kind == ContentJsonSchemaKind.String)
            {
                value = ContentJsonScalar.FromString($"New {registration.DisplayName}");
            }
            else
            {
                value = CreateDefaultValue(property);
            }

            node.Add(property.Name, value);
        }

        if (node.Get(registration.IdentityProperty!) is null)
            node.Insert(0, registration.IdentityProperty!, ContentJsonScalar.FromString(identity));
        return node;
    }

    public static string NextUniqueId(ContentJsonArray array, ContentTypeRegistration registration, string baseId)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in array.Items)
        {
            if (item.Value is ContentJsonObject obj &&
                ReadString(obj, registration.IdentityProperty) is { Length: > 0 } existing)
            {
                used.Add(existing);
            }
        }

        var candidate = baseId;
        var suffix = 2;
        while (used.Contains(candidate))
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"{baseId}-{suffix}");
            suffix++;
        }
        return candidate;
    }

    private static ContentJsonNode CreateDefaultValue(ContentJsonPropertySchema property)
    {
        if (!property.Required && property.AllowsNull)
            return ContentJsonScalar.CreateNull();
        return CreateDefaultValue(property.Schema);
    }

    private static ContentJsonNode CreateDefaultValue(ContentJsonSchema schema) =>
        schema.Kind switch
        {
            ContentJsonSchemaKind.String => ContentJsonScalar.FromString(string.Empty),
            ContentJsonSchemaKind.Number => ContentJsonScalar.FromNumber(0),
            ContentJsonSchemaKind.Integer => ContentJsonScalar.FromNumber(0),
            ContentJsonSchemaKind.Boolean => ContentJsonScalar.FromBoolean(false),
            ContentJsonSchemaKind.Enum => ContentJsonScalar.FromString(schema.EnumValues.FirstOrDefault() ?? string.Empty),
            ContentJsonSchemaKind.Array => new ContentJsonArray(),
            ContentJsonSchemaKind.Object => CreateDefaultObject(schema),
            _ => ContentJsonScalar.CreateNull()
        };

    private static ContentJsonObject CreateDefaultObject(ContentJsonSchema schema)
    {
        var obj = new ContentJsonObject();
        foreach (var property in schema.Properties)
            obj.Add(property.Name, CreateDefaultValue(property));
        return obj;
    }

    private static string? ReadString(ContentJsonObject obj, string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
            return null;
        return obj.Get(propertyName) switch
        {
            ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue,
            ContentJsonScalar scalar => scalar.RawText,
            _ => null
        };
    }
}
