using System.Diagnostics;

namespace NullByte.Domain.Networking;

[DebuggerDisplay("{ToString(),nq}")]
public readonly record struct ServerId
{
    public ServerId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("A server ID cannot be empty.", nameof(value));

        Value = value;
    }

    public Guid Value { get; }

    public static ServerId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString("D");
}
