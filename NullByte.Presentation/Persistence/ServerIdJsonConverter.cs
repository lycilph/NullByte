using NullByte.Core.Gameplay.Network;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Presentation.Persistence;

internal sealed class ServerIdJsonConverter : JsonConverter<ServerId>
{
    public override ServerId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Server IDs must be JSON strings.");

        if (!ServerId.TryCreate(reader.GetString(), out var serverId))
            throw new JsonException("Server IDs must be non-empty and trimmed.");

        return serverId;
    }

    public override void Write(Utf8JsonWriter writer, ServerId value, JsonSerializerOptions options)
    {
        if (!value.IsValid)
            throw new JsonException("Cannot serialize an invalid server ID.");
        writer.WriteStringValue(value.Value.ToString("D"));
    }
}
