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

        return TerminalCommandLineParseResult.Success(scan.Arguments);
    }

    /// <summary>
    /// Parses the input prefix up to the caret. Unlike execution parsing, incomplete
    /// quotes and escapes are accepted because the user may still be typing them.
    /// </summary>
    public TerminalCommandLineCompletionParseResult ParseForCompletion(string commandLine, int cursorPosition)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        ArgumentOutOfRangeException.ThrowIfNegative(cursorPosition);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cursorPosition, commandLine.Length);

        var prefix = commandLine[..cursorPosition];
        var scan = Scan(prefix);
        var arguments = scan.Arguments.ToArray();
        var currentArgumentIndex = arguments.Length;

        if (scan.TokenStarted)
        {
            currentArgumentIndex--;
        }
        else
        {
            arguments = [.. arguments, string.Empty];
        }

        return new TerminalCommandLineCompletionParseResult(
            arguments,
            currentArgumentIndex,
            scan.TokenStart,
            cursorPosition - scan.TokenStart,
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
                {
                    escaped = true;
                }
                else if (character == '"')
                {
                    quote = null;
                }
                else
                {
                    token.Append(character);
                }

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

        AddTokenIfStarted(arguments, token, ref tokenStarted);
        return new ScanResult(arguments, tokenStarted, tokenStart, quote, escaped);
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
        bool TokenStarted,
        int TokenStart,
        char? Quote,
        bool IsEscaped);
}
