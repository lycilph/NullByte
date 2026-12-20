using System.Text;

namespace NullByte.Presentation.Terminal;

public static class TerminalCommandParser
{
    public static bool TryTokenize(string input, out IReadOnlyList<string> arguments, out string? error)
    {
        arguments = [];
        error = null;

        var tokens = new List<string>();
        var current = new StringBuilder();
        var inToken = false;
        char? quote = null;

        foreach (var character in input)
        {
            if (quote is not null)
            {
                if (character == quote)
                    quote = null;
                else
                    current.Append(character);
                continue;
            }

            if (character is '"' or '\'')
            {
                quote = character;
                inToken = true;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                if (inToken)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    inToken = false;
                }

                continue;
            }

            current.Append(character);
            inToken = true;
        }

        if (quote is not null)
        {
            error = "Unterminated quote.";
            return false;
        }

        if (inToken)
            tokens.Add(current.ToString());

        arguments = tokens;
        return true;
    }
}
