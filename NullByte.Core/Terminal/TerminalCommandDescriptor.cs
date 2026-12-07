namespace NullByte.Core.Terminal;

/// <summary>
/// Describes a terminal command independently of its execution implementation.
/// </summary>
public sealed record TerminalCommandDescriptor(
    string Name,
    string Description,
    string Usage,
    IReadOnlyList<string>? Aliases = null,
    IReadOnlyList<TerminalCommandArgumentDescriptor>? Arguments = null);
