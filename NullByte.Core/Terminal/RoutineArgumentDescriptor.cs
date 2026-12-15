namespace NullByte.Core.Terminal;

/// <summary>
/// Describes one argument accepted by a terminal command.
/// </summary>
public sealed record RoutineArgumentDescriptor(
    string Name,
    string Description,
    bool IsRequired);
