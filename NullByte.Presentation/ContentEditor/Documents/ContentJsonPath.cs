using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Documents;

/// <summary>JSON Pointer helpers (RFC 6901) used for content paths and diagnostics.</summary>
public static class ContentJsonPath
{
    public static string Property(string parent, string name) =>
        $"{parent}/{Escape(name)}";

    public static string Index(string parent, int index) =>
        string.Create(CultureInfo.InvariantCulture, $"{parent}/{index}");

    public static bool TryResolve(ContentJsonNode root, string path, out ContentJsonNode? node)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(path);

        node = root;
        if (path.Length == 0)
            return true;
        if (path[0] != '/')
            return false;

        foreach (var rawToken in path[1..].Split('/'))
        {
            var token = Unescape(rawToken);
            switch (node)
            {
                case ContentJsonObject obj:
                    node = obj.Get(token);
                    if (node is null)
                        return false;
                    break;
                case ContentJsonArray array:
                    if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
                        index < 0 ||
                        index >= array.Items.Count)
                    {
                        node = null;
                        return false;
                    }
                    node = array.Items[index].Value;
                    break;
                default:
                    node = null;
                    return false;
            }
        }

        return true;
    }

    private static string Escape(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal)
            .Replace("/", "~1", StringComparison.Ordinal);

    private static string Unescape(string token) =>
        token.Replace("~1", "/", StringComparison.Ordinal)
            .Replace("~0", "~", StringComparison.Ordinal);
}
