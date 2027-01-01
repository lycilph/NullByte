namespace NullByte.Presentation.ContentEditor.Documents;

public enum ContentJsonNodeKind
{
    Object,
    Array,
    String,
    Number,
    Boolean,
    Null
}

public abstract class ContentJsonNode
{
    public abstract ContentJsonNodeKind Kind { get; }

    public abstract ContentJsonNode Clone();
}
