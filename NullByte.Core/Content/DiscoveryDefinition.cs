namespace NullByte.Core.Content;

public sealed record DiscoveryDefinition(
    string Id,
    string TextTemplate,
    string Hostname,
    string Path,
    string? Classification = null);
