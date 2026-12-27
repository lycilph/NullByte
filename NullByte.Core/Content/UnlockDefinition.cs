namespace NullByte.Core.Content;

public sealed record UnlockDefinition(
    string Id,
    string Name,
    string Description,
    bool InitiallyAvailable = false);
