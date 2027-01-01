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

    /// <summary>1-based source line where this node starts when parsed; zero when constructed or edited.</summary>
    public int Line { get; internal set; }

    /// <summary>1-based source column where this node starts when parsed; zero when constructed or edited.</summary>
    public int Column { get; internal set; }

    public abstract ContentJsonNode Clone();
}
