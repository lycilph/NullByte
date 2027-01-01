using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonProperty
{
    private readonly string rawName;

    public ContentJsonProperty(
        string name,
        ContentJsonNode value,
        IReadOnlyList<string>? leadingComments = null)
        : this(name, value, JsonSerializer.Serialize(name), leadingComments)
    {
    }

    internal ContentJsonProperty(
        string name,
        ContentJsonNode value,
        string rawName,
        IReadOnlyList<string>? leadingComments = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(rawName);

        Name = name;
        Value = value;
        this.rawName = rawName;
        LeadingComments = leadingComments?.ToArray() ?? [];
    }

    public string Name { get; }

    public ContentJsonNode Value { get; set; }

    public IReadOnlyList<string> LeadingComments { get; }

    /// <summary>1-based source line of the property name when parsed; zero when constructed or edited.</summary>
    public int Line { get; internal set; }

    /// <summary>1-based source column of the property name when parsed; zero when constructed or edited.</summary>
    public int Column { get; internal set; }

    internal string RawName => rawName;

    internal ContentJsonProperty Clone() =>
        new(Name, Value.Clone(), rawName, [.. LeadingComments]);
}
