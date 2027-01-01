using System.Text;

namespace NullByte.Presentation.ContentEditor.Documents;

internal static class ContentJsonSerializer
{
    private const string IndentUnit = "  ";

    public static string Serialize(ContentJsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var builder = new StringBuilder();
        WriteComments(builder, document.LeadingComments, 0);
        WriteNode(builder, document.Root, 0);
        if (document.TrailingComments.Count > 0)
        {
            builder.Append('\n');
            WriteComments(builder, document.TrailingComments, 0);
        }

        builder.Append('\n');
        return builder.ToString();
    }

    private static void WriteNode(StringBuilder builder, ContentJsonNode node, int level)
    {
        switch (node)
        {
            case ContentJsonObject obj:
                WriteObject(builder, obj, level);
                break;
            case ContentJsonArray array:
                WriteArray(builder, array, level);
                break;
            case ContentJsonScalar scalar:
                builder.Append(scalar.RawText);
                break;
            default:
                throw new InvalidOperationException($"Unsupported JSON node '{node.GetType().Name}'.");
        }
    }

    private static void WriteObject(StringBuilder builder, ContentJsonObject obj, int level)
    {
        if (obj.Properties.Count == 0 && obj.TrailingComments.Count == 0)
        {
            builder.Append("{}");
            return;
        }

        builder.Append('{');
        builder.Append('\n');
        for (var i = 0; i < obj.Properties.Count; i++)
        {
            var property = obj.Properties[i];
            WriteComments(builder, property.LeadingComments, level + 1);
            WriteIndent(builder, level + 1);
            builder.Append(property.RawName);
            builder.Append(": ");
            WriteNode(builder, property.Value, level + 1);
            if (i + 1 < obj.Properties.Count)
                builder.Append(',');
            builder.Append('\n');
        }
        WriteComments(builder, obj.TrailingComments, level + 1);
        WriteIndent(builder, level);
        builder.Append('}');
    }

    private static void WriteArray(StringBuilder builder, ContentJsonArray array, int level)
    {
        if (array.Items.Count == 0 && array.TrailingComments.Count == 0)
        {
            builder.Append("[]");
            return;
        }

        builder.Append('[');
        builder.Append('\n');
        for (var i = 0; i < array.Items.Count; i++)
        {
            var item = array.Items[i];
            WriteComments(builder, item.LeadingComments, level + 1);
            WriteIndent(builder, level + 1);
            WriteNode(builder, item.Value, level + 1);
            if (i + 1 < array.Items.Count)
                builder.Append(',');
            builder.Append('\n');
        }
        WriteComments(builder, array.TrailingComments, level + 1);
        WriteIndent(builder, level);
        builder.Append(']');
    }

    private static void WriteComments(StringBuilder builder, IReadOnlyList<string> comments, int level)
    {
        foreach (var comment in comments)
        {
            WriteIndent(builder, level);
            builder.Append(comment);
            builder.Append('\n');
        }
    }

    private static void WriteIndent(StringBuilder builder, int level)
    {
        for (var i = 0; i < level; i++)
            builder.Append(IndentUnit);
    }
}
