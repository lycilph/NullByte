using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>Editable field over a shared backing property.</summary>
public sealed class ContentDefinitionFieldViewModel : ObservableObject
{
    private readonly ContentJsonProperty property;
    private readonly ContentJsonPropertySchema? schema;
    private readonly Action onChanged;
    private string value;
    private string? error;
    private bool isHighlighted;

    internal ContentDefinitionFieldViewModel(
        ContentJsonProperty property,
        ContentJsonPropertySchema? schema,
        Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(onChanged);

        this.property = property;
        this.schema = schema;
        this.onChanged = onChanged;
        value = ReadDisplayValue(property.Value, schema);
    }

    public string Name => property.Name;

    public ContentJsonNodeKind Kind => property.Value.Kind;

    public string? Error
    {
        get => error;
        private set => SetProperty(ref error, value);
    }

    public bool IsHighlighted
    {
        get => isHighlighted;
        internal set => SetProperty(ref isHighlighted, value);
    }

    public string Value
    {
        get => value;
        set
        {
            var incoming = value ?? string.Empty;
            if (!TryCreateNode(incoming, out var node, out var normalized, out var applyError))
            {
                SetProperty(ref this.value, incoming, nameof(Value));
                Error = applyError;
                return;
            }

            var changed = !NodesEqual(property.Value, node);
            SetProperty(ref this.value, normalized, nameof(Value));
            Error = null;
            if (!changed)
                return;

            property.Value = node;
            onChanged();
        }
    }

    private bool TryCreateNode(
        string incoming,
        out ContentJsonNode node,
        out string normalized,
        out string? validationError)
    {
        var expectedKind = schema?.Schema.Kind;
        var trimmed = incoming.Trim();
        if (schema is { AllowsNull: true } &&
            expectedKind == ContentJsonSchemaKind.String &&
            incoming.Length == 0)
        {
            node = ContentJsonScalar.CreateNull();
            normalized = string.Empty;
            validationError = null;
            return true;
        }
        if (schema is { AllowsNull: true } &&
            string.Equals(trimmed, "null", StringComparison.Ordinal))
        {
            node = ContentJsonScalar.CreateNull();
            normalized = "null";
            validationError = null;
            return true;
        }

        var kind = expectedKind ?? KindFromNode(property.Value);
        switch (kind)
        {
            case ContentJsonSchemaKind.String:
                node = ContentJsonScalar.FromString(incoming);
                normalized = incoming;
                validationError = null;
                return true;

            case ContentJsonSchemaKind.Number:
                normalized = trimmed;
                if (!ContentJsonScalar.IsValidNumberLiteral(normalized))
                {
                    node = null!;
                    validationError = $"'{incoming}' is not a valid JSON number.";
                    return false;
                }
                node = ContentJsonScalar.FromNumber(normalized);
                validationError = null;
                return true;

            case ContentJsonSchemaKind.Integer:
                normalized = trimmed;
                if (!long.TryParse(normalized, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                {
                    node = null!;
                    validationError = $"'{incoming}' is not a valid whole number.";
                    return false;
                }
                node = ContentJsonScalar.FromNumber(normalized);
                validationError = null;
                return true;

            case ContentJsonSchemaKind.Boolean:
                normalized = trimmed.ToLowerInvariant();
                if (normalized is not ("true" or "false"))
                {
                    node = null!;
                    validationError = "Expected 'true' or 'false'.";
                    return false;
                }
                node = ContentJsonScalar.FromBoolean(normalized == "true");
                validationError = null;
                return true;

            case ContentJsonSchemaKind.Enum:
                normalized = incoming;
                if (schema is { Schema.EnumValues.Count: > 0 } &&
                    !schema.Schema.EnumValues.Contains(incoming, StringComparer.Ordinal))
                {
                    node = null!;
                    validationError = $"Expected one of: {string.Join(", ", schema.Schema.EnumValues)}.";
                    return false;
                }
                node = ContentJsonScalar.FromString(incoming);
                validationError = null;
                return true;

            case ContentJsonSchemaKind.Array:
                return TryParseStructuredNode(
                    incoming,
                    ContentJsonSchemaKind.Array,
                    out node,
                    out normalized,
                    out validationError);

            case ContentJsonSchemaKind.Object:
            case ContentJsonSchemaKind.Any:
                return TryParseStructuredNode(
                    incoming,
                    expectedKind ?? ContentJsonSchemaKind.Any,
                    out node,
                    out normalized,
                    out validationError);

            case null:
                if (property.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.Null })
                {
                    normalized = trimmed;
                    if (!string.Equals(trimmed, "null", StringComparison.Ordinal))
                    {
                        node = null!;
                        validationError = "Expected 'null'.";
                        return false;
                    }
                    node = ContentJsonScalar.CreateNull();
                    validationError = null;
                    return true;
                }
                return TryParseStructuredNode(
                    incoming,
                    ContentJsonSchemaKind.Any,
                    out node,
                    out normalized,
                    out validationError);

            default:
                throw new InvalidOperationException($"Unsupported schema kind '{kind}'.");
        }
    }

    private static bool TryParseStructuredNode(
        string incoming,
        ContentJsonSchemaKind expectedKind,
        out ContentJsonNode node,
        out string normalized,
        out string? validationError)
    {
        try
        {
            var parsed = ContentJsonDocument.Parse(incoming).Root;
            if (expectedKind == ContentJsonSchemaKind.Array && parsed is not ContentJsonArray)
            {
                node = null!;
                normalized = incoming;
                validationError = "Expected a JSON array.";
                return false;
            }
            if (expectedKind == ContentJsonSchemaKind.Object && parsed is not ContentJsonObject)
            {
                node = null!;
                normalized = incoming;
                validationError = "Expected a JSON object.";
                return false;
            }

            node = parsed;
            normalized = incoming;
            validationError = null;
            return true;
        }
        catch (ContentJsonParseException exception)
        {
            node = null!;
            normalized = incoming;
            validationError = $"Invalid JSON: {exception.Message}";
            return false;
        }
    }

    private static ContentJsonSchemaKind? KindFromNode(ContentJsonNode node) =>
        node switch
        {
            ContentJsonObject => ContentJsonSchemaKind.Object,
            ContentJsonArray => ContentJsonSchemaKind.Array,
            ContentJsonScalar { Kind: ContentJsonNodeKind.String } => ContentJsonSchemaKind.String,
            ContentJsonScalar { Kind: ContentJsonNodeKind.Number } => ContentJsonSchemaKind.Number,
            ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean } => ContentJsonSchemaKind.Boolean,
            _ => null
        };

    private static bool NodesEqual(ContentJsonNode current, ContentJsonNode updated)
    {
        if (current is ContentJsonScalar currentScalar &&
            updated is ContentJsonScalar updatedScalar)
        {
            if (currentScalar.Kind != updatedScalar.Kind)
                return false;
            return currentScalar.Kind == ContentJsonNodeKind.String
                ? string.Equals(
                    currentScalar.StringValue ?? string.Empty,
                    updatedScalar.StringValue ?? string.Empty,
                    StringComparison.Ordinal)
                : string.Equals(currentScalar.RawText, updatedScalar.RawText, StringComparison.Ordinal);
        }
        if (current.GetType() != updated.GetType())
            return false;
        return string.Equals(SerializeNode(current), SerializeNode(updated), StringComparison.Ordinal);
    }

    private static string SerializeNode(ContentJsonNode node) =>
        new ContentJsonDocument(node, [], []).Serialize().TrimEnd('\n');

    private static string ReadDisplayValue(ContentJsonNode node, ContentJsonPropertySchema? schema)
    {
        if (node is ContentJsonScalar scalar)
        {
            if (scalar.Kind == ContentJsonNodeKind.String)
                return scalar.StringValue ?? string.Empty;
            if (scalar.Kind == ContentJsonNodeKind.Null &&
                schema is { AllowsNull: true, Schema.Kind: ContentJsonSchemaKind.String })
            {
                return string.Empty;
            }
            return scalar.RawText;
        }

        return SerializeNode(node);
    }
}
