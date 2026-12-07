using NullByte.Core.GameRuntime.Views;

namespace NullByte.Core.Terminal;

/// <summary>
/// Command-specific completion input. Arguments excludes the active argument.
/// GameView is an immutable snapshot and is safe to inspect without entering the game mailbox.
/// </summary>
public sealed record TerminalCommandCompletionContext(
    IReadOnlyList<string> Arguments,
    string CurrentArgument,
    int ArgumentIndex,
    GameView GameView,
    char? QuoteCharacter);
