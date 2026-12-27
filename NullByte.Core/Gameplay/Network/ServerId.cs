namespace NullByte.Core.Gameplay.Network;

/// <summary>
/// Stable, opaque GUID server identity. Hostnames are mutable player-facing labels;
/// this ID is the canonical key for servers, connections, player references, files and operations.
/// </summary>
public readonly record struct ServerId
{
    public ServerId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("Server IDs must be non-empty GUIDs.", nameof(value));
        Value = value;
    }

    public ServerId(string value)
        : this(Parse(value))
    {
    }

    public Guid Value { get; }

    public bool IsValid => Value != Guid.Empty;

    public static bool TryCreate(Guid value, out ServerId serverId)
    {
        if (value == Guid.Empty)
        {
            serverId = default;
            return false;
        }

        serverId = new ServerId(value);
        return true;
    }

    public static bool TryCreate(string? value, out ServerId serverId)
    {
        if (!TryParseValue(value, out var guid))
        {
            serverId = default;
            return false;
        }

        serverId = new ServerId(guid);
        return true;
    }

    public static bool TryParse(string? value, out ServerId serverId) =>
        TryCreate(value, out serverId);

    public override string ToString() => Value.ToString("D");

    private static Guid Parse(string value) =>
        TryParseValue(value, out var guid)
            ? guid
            : throw new ArgumentException("Server IDs must be non-empty GUID strings.", nameof(value));

    private static bool TryParseValue(string? value, out Guid guid)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value != value.Trim() ||
            !Guid.TryParseExact(value, "D", out guid) ||
            guid == Guid.Empty)
        {
            guid = Guid.Empty;
            return false;
        }

        return true;
    }
}
