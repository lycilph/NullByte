namespace NullByte.Content.Narrative;

/// <summary>Root of authored file-based discovery content.</summary>
public sealed record DiscoveryContentDefinition
{
    public IReadOnlyList<DiscoveryDefinition?>? Discoveries { get; init; } = [];
}

/// <summary>A player-facing virtual file that can be discovered by reading it.</summary>
public sealed record DiscoveryDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Hostname { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string Requirement { get; init; } = "optional";
    public string Message { get; init; } = string.Empty;
    public string FileContent { get; init; } = string.Empty;
}
