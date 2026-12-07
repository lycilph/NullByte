namespace NullByte.Core.Terminal;

/// <summary>
/// A completion candidate. ReplacementText is inserted into the active token;
/// DisplayText and Description are presentation-only.
/// </summary>
public sealed record TerminalCommandSuggestion(
    string DisplayText,
    string ReplacementText,
    string? Description = null);
