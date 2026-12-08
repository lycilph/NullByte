namespace NullByte.Core.Terminal;

/// <summary>
/// Completion candidates and the input range they replace.
/// </summary>
public sealed record TerminalCommandCompletionResult(
    int ReplacementStart,
    int ReplacementLength,
    IReadOnlyList<TerminalCommandSuggestion> Suggestions);
