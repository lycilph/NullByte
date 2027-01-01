using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Framework;

public sealed class ContentDefinitionEditorViewModel
{
    public ContentDefinitionEditorViewModel(ContentJsonNode node, Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(onChanged);

        Node = node;
        Fields = node is ContentJsonObject obj
            ? obj.Properties
                .Where(property => property.Value is ContentJsonScalar)
                .Select(property => new ContentDefinitionFieldViewModel(property, onChanged))
                .ToArray()
            : [];
    }

    public ContentJsonNode Node { get; }

    public IReadOnlyList<ContentDefinitionFieldViewModel> Fields { get; }

    public ContentDefinitionFieldViewModel? FindField(string name) =>
        Fields.FirstOrDefault(field => string.Equals(field.Name, name, StringComparison.Ordinal));
}
