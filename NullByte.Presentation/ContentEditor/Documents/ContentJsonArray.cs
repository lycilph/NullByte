namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonArray : ContentJsonNode
{
    private readonly List<ContentJsonArrayItem> items = [];

    public ContentJsonArray(IEnumerable<ContentJsonArrayItem>? items = null)
    {
        if (items is null)
            return;

        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item);
            this.items.Add(item);
        }
    }

    public override ContentJsonNodeKind Kind => ContentJsonNodeKind.Array;

    public IReadOnlyList<ContentJsonArrayItem> Items => items;

    public IReadOnlyList<string> TrailingComments { get; internal set; } = [];

    public ContentJsonArray Add(ContentJsonNode value) =>
        Insert(items.Count, value);

    public ContentJsonArray Insert(int index, ContentJsonNode value, IReadOnlyList<string>? leadingComments = null) =>
        Insert(index, new ContentJsonArrayItem(value, leadingComments));

    public ContentJsonArray Insert(int index, ContentJsonArrayItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (index < 0 || index > items.Count)
            throw new ArgumentOutOfRangeException(nameof(index));

        items.Insert(index, item);
        return this;
    }

    public ContentJsonArray Replace(int index, ContentJsonNode value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= items.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        ArgumentNullException.ThrowIfNull(value);

        items[index].Value = value;
        return this;
    }

    public ContentJsonArray RemoveAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= items.Count)
            throw new ArgumentOutOfRangeException(nameof(index));

        items.RemoveAt(index);
        return this;
    }

    public override ContentJsonArray Clone() =>
        new(items.Select(item => item.Clone()))
        {
            TrailingComments = [.. TrailingComments]
        };
}
