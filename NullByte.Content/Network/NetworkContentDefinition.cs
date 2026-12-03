namespace NullByte.Content.Network;

public sealed record NetworkContentDefinition
{
    public IReadOnlyList<ServerContentDefinition> Servers { get; init; } = [];
    public IReadOnlyList<ConnectionContentDefinition> Connections { get; init; } = [];
}
