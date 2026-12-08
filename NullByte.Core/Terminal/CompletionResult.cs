namespace NullByte.Core.Terminal;

/// <summary>
/// Completion candidates and the input range they replace.
/// </summary>
public sealed record CompletionResult(
    int ReplacementStart,
    int ReplacementLength,
    IReadOnlyList<CommandSuggestion> Suggestions);
