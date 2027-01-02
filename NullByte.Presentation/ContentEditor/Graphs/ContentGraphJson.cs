using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graphs;

internal static class ContentGraphJson
{
    public static ContentJsonObject? Root(ContentPackWorkspace workspace, string sectionKey) =>
        workspace.FindDocumentBySection(sectionKey)?.Root as ContentJsonObject;

    public static ContentJsonArray? Array(ContentJsonObject? root, string property) =>
        root?.Get(property) as ContentJsonArray;

    public static string? String(ContentJsonObject? obj, string property) =>
        obj?.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar
            ? scalar.StringValue
            : null;

    public static string? RawString(ContentJsonObject? obj, string property) =>
        obj?.Get(property) is ContentJsonScalar scalar ? scalar.RawText : null;

    public static bool RemoveReference(ContentJsonArray array, ContentJsonNode node)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentNullException.ThrowIfNull(node);
        for (var index = array.Items.Count - 1; index >= 0; index--)
        {
            if (ReferenceEquals(array.Items[index].Value, node))
            {
                array.RemoveAt(index);
                return true;
            }
        }
        return false;
    }

    public static ContentJsonObject? ResolveObject(ContentPackWorkspace workspace, string sectionKey, string? jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath))
            return null;
        var document = workspace.FindDocumentBySection(sectionKey);
        if (document is null || !ContentJsonPath.TryResolve(document.Root, jsonPath, out var node))
            return null;
        return node as ContentJsonObject;
    }

    public static string? LastPathSegment(string? jsonPath) =>
        string.IsNullOrWhiteSpace(jsonPath)
            ? null
            : jsonPath[(jsonPath.LastIndexOf('/') + 1)..]
                .Replace("~1", "/", StringComparison.Ordinal)
                .Replace("~0", "~", StringComparison.Ordinal);
}
