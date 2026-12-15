namespace NullByte.Content.Network;

public sealed record NetworkContentDefinition
{
    public IReadOnlyList<ServerDefinition> Servers { get; init; } = [];
    public IReadOnlyList<ConnectionDefinition> Connections { get; init; } = [];
}
