namespace NullByte.ConsoleUI.Commands;

/// <summary>
/// Describes a keyboard shortcut that invokes a command through the normal dispatcher.
/// </summary>
public sealed record HotkeyBinding(
    ConsoleKey Key,
    ConsoleModifiers Modifiers = 0,
    string? Hint = null);
