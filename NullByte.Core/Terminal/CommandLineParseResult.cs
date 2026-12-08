namespace NullByte.Core.Terminal;

/// <summary>
/// The result of parsing one terminal command line.
/// </summary>
public sealed record CommandLineParseResult(
    bool IsSuccess,
    IReadOnlyList<string> Arguments,
    string? ErrorMessage)
{
    public static CommandLineParseResult Success(IReadOnlyList<string> arguments) =>
        new(true, arguments, null);

    public static CommandLineParseResult Failure(string errorMessage) =>
        new(false, Array.Empty<string>(), errorMessage);
}
