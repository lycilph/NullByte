namespace NullByte.Core.Gameplay.Network;

/// <summary>
/// Stable, opaque server identity. Hostnames are mutable player-facing labels; this ID
/// is the canonical key for servers, connections, player references, files and operations.
/// </summary>
public readonly record struct ServerId
{
    public ServerId(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
            throw new ArgumentException("Server IDs must be non-empty and trimmed.", nameof(value));
        Value = value;
    }

    public string Value { get; }

    public bool IsValid => !string.IsNullOrWhiteSpace(Value) && Value == Value.Trim();

    public static bool TryCreate(string? value, out ServerId serverId)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
        {
            serverId = default;
            return false;
        }

        serverId = new ServerId(value);
        return true;
    }

    public override string ToString() => Value ?? string.Empty;
}
