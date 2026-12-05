namespace NullByte.Infrastructure.Content;

internal static class ContentLoadOptions
{
    public const int CurrentFormatVersion = 1;
    public const string ManifestFileName = "manifest.json";

    public static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };
}
