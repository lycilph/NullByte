namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonObject : ContentJsonNode
{
    private readonly List<ContentJsonProperty> properties = [];

    public ContentJsonObject(IEnumerable<ContentJsonProperty>? properties = null)
    {
        if (properties is null)
            return;

        foreach (var property in properties)
        {
            ArgumentNullException.ThrowIfNull(property);
            if (this.properties.Any(existing => string.Equals(existing.Name, property.Name, StringComparison.Ordinal)))
                throw new ArgumentException($"Duplicate property '{property.Name}'.", nameof(properties));
            this.properties.Add(property);
        }
    }

    public override ContentJsonNodeKind Kind => ContentJsonNodeKind.Object;

    public IReadOnlyList<ContentJsonProperty> Properties => properties;

    public IReadOnlyList<string> TrailingComments { get; internal set; } = [];

    public ContentJsonProperty? FindProperty(string name) =>
        properties.FirstOrDefault(property => string.Equals(property.Name, name, StringComparison.Ordinal));

    public ContentJsonNode? Get(string name) => FindProperty(name)?.Value;

    public ContentJsonNode? GetScalarValue(string name)
    {
        var value = Get(name);
        return value is ContentJsonScalar ? value : null;
    }

    public ContentJsonObject Set(string name, ContentJsonNode value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        var property = FindProperty(name);
        if (property is null)
            return Add(name, value);

        property.Value = value;
        return this;
    }

    public ContentJsonObject Add(string name, ContentJsonNode value) =>
        Insert(properties.Count, name, value);

    public ContentJsonObject Insert(int index, string name, ContentJsonNode value) =>
        Insert(index, new ContentJsonProperty(name, value));

    public ContentJsonObject Insert(int index, ContentJsonProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (index < 0 || index > properties.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (FindProperty(property.Name) is not null)
            throw new ArgumentException($"Property '{property.Name}' already exists.", nameof(property));

        properties.Insert(index, property);
        return this;
    }

    public bool Remove(string name)
    {
        var property = FindProperty(name);
        return property is not null && properties.Remove(property);
    }

    public override ContentJsonObject Clone() =>
        new(properties.Select(property => property.Clone()))
        {
            TrailingComments = [.. TrailingComments]
        };
}
