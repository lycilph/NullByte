using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.Globalization;
using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.EventRules;

internal static class EventRuleJson
{
    public static readonly string[] KnownConditionPropertyNames =
    [
        "type",
        "conditions",
        "condition",
        "milestoneId",
        "entryId",
        "replyId",
        "discoveryId",
        "capabilityId",
        "programId"
    ];

    public static string? ReadString(ContentJsonObject? obj, string name) =>
        obj?.Get(name) switch
        {
            ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue,
            ContentJsonScalar scalar => scalar.RawText,
            _ => null
        };

    public static bool ReadBoolean(ContentJsonObject? obj, string name, bool fallback = false) =>
        obj?.Get(name) switch
        {
            ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean } scalar => scalar.BooleanValue,
            _ => fallback
        };

    public static string Identifier<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    public static IReadOnlyList<RuleChoice> Choices<TEnum>(params (TEnum Value, string Label)[] labels)
        where TEnum : struct, Enum
    {
        var labelsById = labels.ToDictionary(pair => Identifier(pair.Value), pair => pair.Label, StringComparer.Ordinal);
        return Enum.GetValues<TEnum>()
            .Select(value =>
            {
                var id = Identifier(value);
                return new RuleChoice(id, labelsById.GetValueOrDefault(id, id));
            })
            .ToArray();
    }

    public static ContentJsonObject EnsureObject(ContentJsonObject parent, string property)
    {
        if (parent.Get(property) is ContentJsonObject existing)
            return existing;
        var created = new ContentJsonObject();
        parent.Set(property, created);
        return created;
    }

    public static ContentJsonArray EnsureArray(ContentJsonObject parent, string property)
    {
        if (parent.Get(property) is ContentJsonArray existing)
            return existing;
        var created = new ContentJsonArray();
        parent.Set(property, created);
        return created;
    }

    public static ContentJsonObject CreateDefaultConditionObject()
    {
        var definition = ConditionCatalogue.Conditions
            .First(candidate =>
                candidate.Contexts.Contains(ConditionContext.Rule) &&
                candidate.Properties.Length == 0);
        var node = new ContentJsonObject();
        node.Add("type", ContentJsonScalar.FromString(definition.Id));
        return node;
    }

    public static void ClearProperties(ContentJsonObject obj)
    {
        while (obj.Properties.Count > 0)
            obj.Remove(obj.Properties[^1].Name);
    }

    public static string FormatScalarText(ContentJsonNode? node) => node switch
    {
        ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue ?? string.Empty,
        ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean } scalar => scalar.BooleanValue ? "true" : "false",
        ContentJsonScalar scalar => scalar.RawText,
        _ => string.Empty
    };

    public static bool TryParseScalar(
        RuleFieldType type,
        IReadOnlyList<string> allowedValues,
        string text,
        out ContentJsonNode node,
        out string? error)
    {
        node = null!;
        error = null;
        switch (type)
        {
            case RuleFieldType.Boolean:
                {
                    var trimmed = text.Trim();
                    if (!bool.TryParse(trimmed, out var value))
                    {
                        error = "Expected true or false.";
                        return false;
                    }
                    node = ContentJsonScalar.FromBoolean(value);
                    return true;
                }
            case RuleFieldType.Integer:
                {
                    var trimmed = text.Trim();
                    if (!long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                    {
                        error = "Expected an integer.";
                        return false;
                    }
                    node = ContentJsonScalar.FromNumber(value);
                    return true;
                }
            case RuleFieldType.Number:
                {
                    var trimmed = text.Trim();
                    if (!ContentJsonScalar.IsValidNumberLiteral(trimmed) ||
                        !decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    {
                        error = "Expected a finite JSON number.";
                        return false;
                    }
                    node = ContentJsonScalar.FromNumber(trimmed);
                    return true;
                }
            case RuleFieldType.String:
                {
                    if (allowedValues.Count > 0 &&
                        !allowedValues.Contains(text, StringComparer.Ordinal))
                    {
                        error = $"Expected one of: {string.Join(", ", allowedValues)}.";
                        return false;
                    }
                    node = ContentJsonScalar.FromString(text);
                    return true;
                }
            default:
                error = "This property type cannot be edited as a scalar value.";
                return false;
        }
    }
}
