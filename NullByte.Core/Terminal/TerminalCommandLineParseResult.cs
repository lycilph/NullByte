namespace NullByte.Core.Terminal;

/// <summary>
/// The result of parsing one terminal command line.
/// </summary>
public sealed record TerminalCommandLineParseResult(
    bool IsSuccess,
    IReadOnlyList<string> Arguments,
    string? ErrorMessage)
{
    public static TerminalCommandLineParseResult Success(IReadOnlyList<string> arguments) =>
        new(true, arguments, null);

    public static TerminalCommandLineParseResult Failure(string errorMessage) =>
        new(false, Array.Empty<string>(), errorMessage);
}
