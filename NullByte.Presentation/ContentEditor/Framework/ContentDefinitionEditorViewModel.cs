using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;

namespace NullByte.Presentation.ContentEditor.Framework;

public sealed class ContentDefinitionEditorViewModel
{
    public ContentDefinitionEditorViewModel(
        ContentJsonNode node,
        Action onChanged,
        ContentJsonSchema? definitionSchema = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(onChanged);

        Node = node;
        Fields = node is ContentJsonObject obj
            ? obj.Properties
                .Select(property => new ContentDefinitionFieldViewModel(
                    property,
                    definitionSchema?.PropertiesByName.GetValueOrDefault(property.Name),
                    onChanged))
                .ToArray()
            : [];
    }

    public ContentJsonNode Node { get; }

    public IReadOnlyList<ContentDefinitionFieldViewModel> Fields { get; }

    public ContentDefinitionFieldViewModel? FindField(string name) =>
        Fields.FirstOrDefault(field => string.Equals(field.Name, name, StringComparison.Ordinal));

    public void HighlightProperty(string? jsonPath)
    {
        var name = string.Empty;
        if (!string.IsNullOrWhiteSpace(jsonPath))
        {
            var lastSlash = jsonPath.LastIndexOf('/');
            name = (lastSlash >= 0 ? jsonPath[(lastSlash + 1)..] : jsonPath)
                .Replace("~1", "/", StringComparison.Ordinal)
                .Replace("~0", "~", StringComparison.Ordinal);
        }

        foreach (var field in Fields)
            field.IsHighlighted = name.Length > 0 && string.Equals(field.Name, name, StringComparison.Ordinal);
    }
}
