namespace NullByte.Content.Network;

/// <summary>
/// Defines an undirected connection between two servers.
/// </summary>
public sealed record ConnectionContentDefinition
{
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
}
