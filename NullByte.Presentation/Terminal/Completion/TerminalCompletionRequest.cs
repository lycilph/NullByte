namespace NullByte.Presentation.Terminal;

public sealed record TerminalCompletionRequest(
    string CurrentToken,
    int ArgumentIndex,
    IReadOnlyList<string> PrecedingArguments);
