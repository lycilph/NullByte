namespace NullByte.Core.Terminal;

/// <summary>
/// Describes one argument accepted by a terminal command.
/// </summary>
public sealed record TerminalCommandArgumentDescriptor(
    string Name,
    string Description,
    bool IsRequired);
