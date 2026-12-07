using System.Text;

namespace NullByte.Core.Terminal;

/// <summary>
/// Tokenizes a terminal command line into arguments using shell-style quoting and escaping.
/// </summary>
public sealed class TerminalCommandLineParser
{
    public TerminalCommandLineParseResult Parse(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);

        List<string> arguments = [];
        var token = new StringBuilder();
        char? quote = null;
        var tokenStarted = false;
        var escaped = false;

        foreach (var character in commandLine)
        {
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
                escaped = true;
                tokenStarted = true;
                continue;
            }

            if (character is '\'' or '"')
            {
                quote = character;
                tokenStarted = true;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                AddTokenIfStarted(arguments, token, ref tokenStarted);
                continue;
            }

            token.Append(character);
            tokenStarted = true;
        }

        if (escaped)
            return TerminalCommandLineParseResult.Failure(
                "The command line ends with an escape character.");

        if (quote is not null)
            return TerminalCommandLineParseResult.Failure(
                $"The {GetQuoteName(quote.Value)} quoted argument is not closed.");

        AddTokenIfStarted(arguments, token, ref tokenStarted);
        return TerminalCommandLineParseResult.Success(arguments);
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

    private static string GetQuoteName(char quote) =>
        quote == '\'' ? "single" : "double";
}
