using System.Text;

namespace NullByte.Core.Terminal;

/// <summary>
/// Tokenizes terminal input for execution and completion using the same quoting rules.
/// </summary>
public sealed class TerminalCommandLineParser
{
    public TerminalCommandLineParseResult Parse(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);

        var scan = Scan(commandLine);
        if (scan.IsEscaped)
            return TerminalCommandLineParseResult.Failure("The command line ends with an escape character.");

        if (scan.Quote is not null)
            return TerminalCommandLineParseResult.Failure(
                $"The {(scan.Quote == '\'' ? "single" : "double")} quoted argument is not closed.");

        IReadOnlyList<string> arguments = scan.TokenStarted
            ? [.. scan.Arguments, scan.CurrentToken]
            : scan.Arguments;
        return TerminalCommandLineParseResult.Success(arguments);
    }

    /// <summary>
    /// Parses the input prefix up to the caret. Incomplete quotes and escapes are
    /// accepted because the user may still be typing them.
    /// </summary>
    public TerminalCommandLineCompletionParseResult ParseForCompletion(string commandLine, int cursorPosition)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        ArgumentOutOfRangeException.ThrowIfNegative(cursorPosition);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cursorPosition, commandLine.Length);

        var scan = Scan(commandLine[..cursorPosition]);
        IReadOnlyList<string> arguments = scan.TokenStarted
            ? [.. scan.Arguments, scan.CurrentToken]
            : [.. scan.Arguments, string.Empty];
        var currentArgumentIndex = arguments.Length - 1;

        return new TerminalCommandLineCompletionParseResult(
            arguments,
            currentArgumentIndex,
            scan.TokenStarted ? scan.TokenStart : cursorPosition,
            scan.TokenStarted ? cursorPosition - scan.TokenStart : 0,
            scan.Quote);
    }

    private static ScanResult Scan(string commandLine)
    {
        List<string> arguments = [];
        var token = new StringBuilder();
        char? quote = null;
        var tokenStarted = false;
        var escaped = false;
        var tokenStart = 0;

        for (var index = 0; index < commandLine.Length; index++)
        {
            var character = commandLine[index];

            if (quote == '\'')
            {
                if (character == '\'')
                    quote = null;
                else
                    token.Append(character);
                continue;
            }

            if (quote == '"')
            {
                if (escaped)
                {
                    token.Append(character);
                    escaped = false;
                }
                else if (character == '\\')
                    escaped = true;
                else if (character == '"')
                    quote = null;
                else
                    token.Append(character);
                continue;
            }

            if (escaped)
            {
                token.Append(character);
                tokenStarted = true;
                escaped = false;
                continue;
            }

            if (character == '\\')
            {
                if (!tokenStarted)
                    tokenStart = index;
                escaped = true;
                tokenStarted = true;
                continue;
            }

            if (character is '\'' or '"')
            {
                if (!tokenStarted)
                    tokenStart = index;
                quote = character;
                tokenStarted = true;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                AddTokenIfStarted(arguments, token, ref tokenStarted);
                continue;
            }

            if (!tokenStarted)
                tokenStart = index;
            token.Append(character);
            tokenStarted = true;
        }

        return new ScanResult(arguments, token.ToString(), tokenStarted, tokenStart, quote, escaped);
    }

    private static void AddTokenIfStarted(
        ICollection<string> arguments,
        StringBuilder token,
        ref bool tokenStarted)
    {
        if (!tokenStarted)
            return;

        arguments.Add(token.ToString());
        token.Clear();
        tokenStarted = false;
    }

    private sealed record ScanResult(
        IReadOnlyList<string> Arguments,
        string CurrentToken,
        bool TokenStarted,
        int TokenStart,
        char? Quote,
        bool IsEscaped);
}
