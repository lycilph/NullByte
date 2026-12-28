using NullByte.Core.Gameplay.Scripting;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Presentation.Persistence;

/// <summary>
/// Strict tagged JSON representation of persisted script storage values. The tag preserves the
/// exact numeric kind stored by a script and rejects unknown or malformed persisted values.
/// </summary>
internal sealed class PersistedScriptValueJsonConverter : JsonConverter<PersistedScriptValue>
{
    private const string TagProperty = "$storageValue";
    private const string KindProperty = "kind";
    private const string NullKind = "null";
    private const string BoolKind = "bool";
    private const string Int32Kind = "int32";
    private const string Int64Kind = "int64";
    private const string RealKind = "real";
    private const string TextKind = "text";
    private const string ListKind = "list";
    private const string MapKind = "map";

    public override bool HandleNull => true;

    public override PersistedScriptValue Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Persisted script storage values must be JSON objects.");

        using var document = JsonDocument.ParseValue(ref reader);
        return ReadValue(document.RootElement, depth: 0);
    }

    public override void Write(
        Utf8JsonWriter writer,
        PersistedScriptValue value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        WriteValue(writer, value, depth: 0);
    }

    private static PersistedScriptValue ReadValue(JsonElement element, int depth)
    {
        if (depth > ScriptStorageCodec.MaxDepth)
            throw new JsonException("Persisted script storage values are nested too deeply.");
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException("Persisted script storage values must be tagged JSON objects.");

        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!properties.TryAdd(property.Name, property.Value))
            {
                throw new JsonException(
                    $"Persisted script storage value contains duplicate property '{property.Name}'.");
            }
        }

        if (!properties.TryGetValue(TagProperty, out var marker) || marker.ValueKind != JsonValueKind.True)
            throw new JsonException("Persisted script storage value is missing the '$storageValue' tag marker.");
        if (!properties.TryGetValue(KindProperty, out var kindElement) || kindElement.ValueKind != JsonValueKind.String)
            throw new JsonException("Persisted script storage value is missing its kind.");

        var kind = kindElement.GetString();
        return kind switch
        {
            NullKind => ReadNull(properties, kind),
            BoolKind => ReadBool(properties, kind),
            Int32Kind => ReadInt32(properties, kind),
            Int64Kind => ReadInt64(properties, kind),
            RealKind => ReadReal(properties, kind),
            TextKind => ReadText(properties, kind),
            ListKind => ReadList(properties, kind, depth),
            MapKind => ReadMap(properties, kind, depth),
            _ => throw new JsonException($"Unknown persisted script storage value kind '{kind}'.")
        };
    }

    private static PersistedScriptValue ReadNull(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind);
        return PersistedScriptValue.Null;
    }

    private static PersistedScriptValue ReadBool(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind, "boolValue");
        var value = properties["boolValue"];
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new JsonException("Persisted bool storage values require a boolean 'boolValue'.");
        return new PersistedScriptValue.BoolValue(value.GetBoolean());
    }

    private static PersistedScriptValue ReadInt32(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind, "int32Value");
        var value = properties["int32Value"];
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var integer))
            throw new JsonException("Persisted int32 storage values require an int32 'int32Value'.");
        return new PersistedScriptValue.Int32Value(integer);
    }

    private static PersistedScriptValue ReadInt64(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind, "int64Value");
        var value = properties["int64Value"];
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var integer))
            throw new JsonException("Persisted int64 storage values require an int64 'int64Value'.");
        return new PersistedScriptValue.Int64Value(integer);
    }

    private static PersistedScriptValue ReadReal(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind, "realValue");
        var value = properties["realValue"];
        if (value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var real) ||
            !double.IsFinite(real))
        {
            throw new JsonException("Persisted real storage values require a finite 'realValue'.");
        }

        return new PersistedScriptValue.RealValue(real);
    }

    private static PersistedScriptValue ReadText(
        Dictionary<string, JsonElement> properties,
        string kind)
    {
        EnsureProperties(properties, kind, "textValue");
        var value = properties["textValue"];
        if (value.ValueKind != JsonValueKind.String)
            throw new JsonException("Persisted text storage values require a string 'textValue'.");
        return new PersistedScriptValue.TextValue(
            value.GetString() ?? throw new JsonException("Persisted text storage values cannot be null."));
    }

    private static PersistedScriptValue ReadList(
        Dictionary<string, JsonElement> properties,
        string kind,
        int depth)
    {
        EnsureProperties(properties, kind, "items");
        var value = properties["items"];
        if (value.ValueKind != JsonValueKind.Array)
            throw new JsonException("Persisted list storage values require an 'items' array.");

        var builder = ImmutableArray.CreateBuilder<PersistedScriptValue>(value.GetArrayLength());
        foreach (var item in value.EnumerateArray())
            builder.Add(ReadValue(item, depth + 1));
        return new PersistedScriptValue.ListValue(builder.ToImmutable());
    }

    private static PersistedScriptValue ReadMap(
        Dictionary<string, JsonElement> properties,
        string kind,
        int depth)
    {
        EnsureProperties(properties, kind, "entries");
        var value = properties["entries"];
        if (value.ValueKind != JsonValueKind.Object)
            throw new JsonException("Persisted map storage values require an 'entries' object.");

        var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
        foreach (var entry in value.EnumerateObject())
        {
            if (builder.ContainsKey(entry.Name))
            {
                throw new JsonException(
                    $"Persisted map storage value contains duplicate key '{entry.Name}'.");
            }

            builder[entry.Name] = ReadValue(entry.Value, depth + 1);
        }

        return new PersistedScriptValue.MapValue(builder.ToImmutable());
    }

    private static void EnsureProperties(
        Dictionary<string, JsonElement> properties,
        string kind,
        params string[] payloadProperties)
    {
        if (properties.Count != payloadProperties.Length + 2 ||
            payloadProperties.Any(name => !properties.ContainsKey(name)))
        {
            throw new JsonException(
                $"Persisted script storage value of kind '{kind}' has missing or unexpected properties.");
        }
    }

    private static void WriteValue(Utf8JsonWriter writer, PersistedScriptValue? value, int depth)
    {
        if (depth > ScriptStorageCodec.MaxDepth)
            throw new JsonException("Persisted script storage values are nested too deeply.");
        if (value is null)
            throw new JsonException("Persisted script storage values cannot be CLR null.");

        writer.WriteStartObject();
        writer.WriteBoolean(TagProperty, true);
        switch (value)
        {
            case PersistedScriptValue.NullValue:
                writer.WriteString(KindProperty, NullKind);
                break;
            case PersistedScriptValue.BoolValue boolean:
                writer.WriteString(KindProperty, BoolKind);
                writer.WriteBoolean("boolValue", boolean.Value);
                break;
            case PersistedScriptValue.Int32Value integer:
                writer.WriteString(KindProperty, Int32Kind);
                writer.WriteNumber("int32Value", integer.Value);
                break;
            case PersistedScriptValue.Int64Value longInteger:
                writer.WriteString(KindProperty, Int64Kind);
                writer.WriteNumber("int64Value", longInteger.Value);
                break;
            case PersistedScriptValue.RealValue real:
                if (!double.IsFinite(real.Value))
                    throw new JsonException("Persisted real storage values must be finite.");
                writer.WriteString(KindProperty, RealKind);
                writer.WriteNumber("realValue", real.Value);
                break;
            case PersistedScriptValue.TextValue text:
                if (text.Value is null)
                    throw new JsonException("Persisted text storage values cannot be null.");
                writer.WriteString(KindProperty, TextKind);
                writer.WriteString("textValue", text.Value);
                break;
            case PersistedScriptValue.ListValue list:
                writer.WriteString(KindProperty, ListKind);
                writer.WriteStartArray("items");
                if (!list.Items.IsDefault)
                {
                    foreach (var item in list.Items)
                        WriteValue(writer, item, depth + 1);
                }

                writer.WriteEndArray();
                break;
            case PersistedScriptValue.MapValue map:
                if (map.Entries is null)
                    throw new JsonException("Persisted map storage values must have initialized entries.");
                writer.WriteString(KindProperty, MapKind);
                writer.WriteStartObject("entries");
                foreach (var (key, entryValue) in map.Entries)
                {
                    if (key is null)
                        throw new JsonException("Persisted map storage keys cannot be null.");
                    writer.WritePropertyName(key);
                    WriteValue(writer, entryValue, depth + 1);
                }

                writer.WriteEndObject();
                break;
            default:
                throw new JsonException(
                    $"Unsupported persisted script storage value type '{value.GetType().Name}'.");
        }

        writer.WriteEndObject();
    }
}
