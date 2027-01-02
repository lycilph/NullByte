using NullByte.Presentation.Content;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.Schema;

public enum ContentJsonSchemaKind
{
    Any,
    String,
    Number,
    Integer,
    Boolean,
    Enum,
    Array,
    Object
}

public sealed record ContentJsonPropertySchema(
    string Name,
    ContentJsonSchema Schema,
    bool Required,
    bool AllowsNull);

public sealed class ContentJsonSchema
{
    public ContentJsonSchemaKind Kind { get; internal init; }

    public IReadOnlyList<ContentJsonPropertySchema> Properties { get; internal set; } = [];

    public IReadOnlyDictionary<string, ContentJsonPropertySchema> PropertiesByName { get; internal set; } =
        new Dictionary<string, ContentJsonPropertySchema>(StringComparer.Ordinal);

    public ContentJsonSchema? ElementSchema { get; internal set; }

    public ContentJsonSchema? AdditionalPropertiesSchema { get; internal set; }

    public IReadOnlyList<string> EnumValues { get; internal init; } = [];
}

/// <summary>
/// Schema metadata derived from the same strict content DTOs used by ContentLoader.
/// Used for editor autocomplete and schema-aware diagnostics without duplicating a second schema.
/// </summary>
public static class ContentJsonSchemaCatalog
{
    private static readonly Dictionary<string, Type> SectionTypes = new(StringComparer.Ordinal)
    {
        ["manifest"] = typeof(ContentManifest),
        ["narrative.entries"] = typeof(NarrativeEntriesDocument),
        ["narrative.discoveries"] = typeof(DiscoveriesDocument),
        ["narrative.dialogues"] = typeof(DialoguesDocument),
        ["narrative.unlocks"] = typeof(UnlocksDocument),
        ["narrative.journalGuideEntries"] = typeof(JournalGuideEntriesDocument),
        ["activities.facilities"] = typeof(FacilitiesDocument),
        ["activities.courses"] = typeof(CoursesDocument),
        ["activities.companies"] = typeof(CompaniesDocument),
        ["activities.crimes"] = typeof(CrimesDocument),
        ["factions"] = typeof(FactionContentDocument),
        ["augmentations"] = typeof(AugmentationContentDocument),
        ["hardware"] = typeof(HardwareContentDocument),
        ["balance"] = typeof(BalanceDocument),
        ["network.setup"] = typeof(NetworkSetupDocument),
        ["network.servers"] = typeof(ServersDocument),
        ["network.connections"] = typeof(ConnectionsDocument),
        ["network.files"] = typeof(NetworkFilesDocument),
        ["programs"] = typeof(ProgramContentDocument),
        ["eventRules"] = typeof(EventRuleContentDocument)
    };

    private static readonly Dictionary<string, ContentJsonSchema> Schemas = BuildSchemas();

    public static ContentJsonSchema? GetSchema(string? sectionKey) =>
        sectionKey is not null && Schemas.TryGetValue(sectionKey, out var schema) ? schema : null;

    public static ContentJsonSchema? GetDefinitionSchema(string? sectionKey, string jsonPath)
    {
        var schema = GetSchema(sectionKey);
        if (schema is null)
            return null;
        if (string.IsNullOrEmpty(jsonPath))
            return schema;
        if (jsonPath[0] != '/')
            return null;

        foreach (var rawToken in jsonPath[1..].Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (schema.Kind != ContentJsonSchemaKind.Object)
                return null;
            var token = rawToken
                .Replace("~1", "/", StringComparison.Ordinal)
                .Replace("~0", "~", StringComparison.Ordinal);
            var property = schema.PropertiesByName.GetValueOrDefault(token);
            if (property is null)
                return null;
            schema = property.Schema;
        }

        return schema.Kind == ContentJsonSchemaKind.Array ? schema.ElementSchema : schema;
    }

    public static string? GetSectionKeyForDocument(string relativePath, string? sectionKey)
    {
        if (!string.IsNullOrWhiteSpace(sectionKey))
            return sectionKey;
        return string.Equals(relativePath, "manifest.json", StringComparison.OrdinalIgnoreCase)
            ? "manifest"
            : null;
    }

    private static Dictionary<string, ContentJsonSchema> BuildSchemas()
    {
        var builder = new SchemaBuilder();
        return SectionTypes.ToDictionary(
            pair => pair.Key,
            pair => builder.Build(pair.Value),
            StringComparer.Ordinal);
    }

    private sealed class SchemaBuilder
    {
        private readonly Dictionary<Type, ContentJsonSchema> cache = [];
        private readonly NullabilityInfoContext nullability = new();

        public ContentJsonSchema Build(Type type)
        {
            if (cache.TryGetValue(type, out var cached))
                return cached;

            if (type.IsEnum)
            {
                var enumSchema = new ContentJsonSchema
                {
                    Kind = ContentJsonSchemaKind.Enum,
                    EnumValues = Enum.GetNames(type)
                        .Select(name => JsonNamingPolicy.CamelCase.ConvertName(name))
                        .ToArray()
                };
                cache[type] = enumSchema;
                return enumSchema;
            }

            if (type == typeof(JsonElement) || type == typeof(JsonElement?))
                return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.Any });

            if (type == typeof(string))
                return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.String });
            if (type == typeof(bool))
                return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.Boolean });
            if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte))
                return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.Integer });
            if (type == typeof(double) || type == typeof(float) || type == typeof(decimal))
                return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.Number });

            if (type.IsArray)
            {
                var arraySchema = new ContentJsonSchema
                {
                    Kind = ContentJsonSchemaKind.Array,
                    ElementSchema = Build(type.GetElementType()!)
                };
                cache[type] = arraySchema;
                return arraySchema;
            }

            if (TryGetDictionaryValueType(type, out var valueType))
            {
                var dictionarySchema = new ContentJsonSchema
                {
                    Kind = ContentJsonSchemaKind.Object,
                    AdditionalPropertiesSchema = Build(valueType)
                };
                cache[type] = dictionarySchema;
                return dictionarySchema;
            }

            if (typeof(IEnumerable).IsAssignableFrom(type) && type.IsGenericType)
            {
                var elementType = type.GetGenericArguments()[0];
                var arraySchema = new ContentJsonSchema
                {
                    Kind = ContentJsonSchemaKind.Array,
                    ElementSchema = Build(elementType)
                };
                cache[type] = arraySchema;
                return arraySchema;
            }

            if (type.IsClass || (type.IsValueType && !type.IsPrimitive))
            {
                var objectSchema = new ContentJsonSchema { Kind = ContentJsonSchemaKind.Object };
                cache[type] = objectSchema;
                var properties = new List<ContentJsonPropertySchema>();
                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (property.GetIndexParameters().Length > 0)
                        continue;

                    var camelName = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                    var propertyType = property.PropertyType;
                    var nullableUnderlying = Nullable.GetUnderlyingType(propertyType);
                    var underlyingType = nullableUnderlying ?? propertyType;
                    // Matched by name: a ScottPlot dependency also declares this attribute.
                    var required = property.CustomAttributes.Any(attribute =>
                        attribute.AttributeType.FullName == "System.Runtime.CompilerServices.RequiredMemberAttribute");
                    bool allowsNull;
                    if (underlyingType.IsValueType)
                    {
                        allowsNull = nullableUnderlying is not null;
                    }
                    else
                    {
                        var info = nullability.Create(property);
                        allowsNull = info.ReadState == NullabilityState.Nullable ||
                            (!required && info.ReadState == NullabilityState.Unknown);
                    }

                    properties.Add(new ContentJsonPropertySchema(
                        camelName,
                        Build(underlyingType),
                        required,
                        allowsNull));
                }

                objectSchema.Properties = properties;
                objectSchema.PropertiesByName = properties.ToDictionary(
                    property => property.Name,
                    StringComparer.Ordinal);
                return objectSchema;
            }

            return Cache(type, new ContentJsonSchema { Kind = ContentJsonSchemaKind.Any });
        }

        private ContentJsonSchema Cache(Type type, ContentJsonSchema schema)
        {
            cache[type] = schema;
            return schema;
        }

        private static bool TryGetDictionaryValueType(Type type, out Type valueType)
        {
            foreach (var candidate in EnumerateTypes(type))
            {
                if (candidate.IsGenericType &&
                    candidate.GetGenericTypeDefinition() == typeof(Dictionary<,>) &&
                    candidate.GetGenericArguments()[0] == typeof(string))
                {
                    valueType = candidate.GetGenericArguments()[1];
                    return true;
                }
            }

            valueType = null!;
            return false;
        }

        private static IEnumerable<Type> EnumerateTypes(Type type)
        {
            for (var current = type; current is not null; current = current.BaseType)
                yield return current;
            foreach (var implemented in type.GetInterfaces())
                yield return implemented;
        }
    }
}
