namespace NullByte.Core.Terminal;

/// <summary>
/// Describes the token under the caret when parsing terminal input for completion.
/// </summary>
public sealed record TerminalCommandLineCompletionParseResult(
    IReadOnlyList<string> Arguments,
    int CurrentArgumentIndex,
    int ReplacementStart,
    int ReplacementLength,
    char? QuoteCharacter);
