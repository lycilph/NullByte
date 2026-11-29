using System.Text.Json.Nodes;

namespace NullByte.Editor.Tests.Infrastructure;

/// <summary>Reads the JSON that the editor service answers with.</summary>
internal static class EditorResponse
{
    public static bool IsOk(JsonObject response) => response["ok"]!.GetValue<bool>();

    /// <summary>The error code, or null when the request succeeded.</summary>
    public static string? Code(JsonObject response) => IsOk(response) ? null : response["error"]!["code"]!.GetValue<string>();

    public static string Message(JsonObject response) => response["error"]!["message"]!.GetValue<string>();

    public static JsonNode Result(JsonObject response) => response["result"]!;

    /// <summary>The entries of a directory listing as "name:type".</summary>
    public static string[] Entries(JsonObject response)
        => Result(response)["entries"]!.AsArray()
            .Select(e => $"{e!["name"]!.GetValue<string>()}:{e["type"]!.GetValue<string>()}")
            .ToArray();
}
