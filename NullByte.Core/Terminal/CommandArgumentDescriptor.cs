namespace NullByte.Core.Terminal;

/// <summary>
/// Describes one argument accepted by a terminal command.
/// </summary>
public sealed record CommandArgumentDescriptor(
    string Name,
    string Description,
    bool IsRequired);
