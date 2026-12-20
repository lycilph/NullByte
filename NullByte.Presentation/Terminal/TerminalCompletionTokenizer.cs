using System.Text;

namespace NullByte.Presentation.Terminal;

public sealed record TerminalCompletionTokenAnalysis(
    IReadOnlyList<string> PrecedingTokens,
    string FinalToken,
    int FinalTokenStart);

public static class TerminalCompletionTokenizer
{
    public static TerminalCompletionTokenAnalysis Analyze(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var tokens = new List<(string Value, string Raw, int Start)>();
        var value = new StringBuilder();
        var inToken = false;
        var tokenStart = 0;
        char? quote = null;

        for (var index = 0; index < input.Length; index++)
        {
            var character = input[index];
            if (quote is not null)
            {
                if (character == quote)
                    quote = null;
                else
                    value.Append(character);
                continue;
            }

            if (character is '"' or '\'')
            {
                if (!inToken)
                {
                    inToken = true;
                    tokenStart = index;
                }

                quote = character;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                if (inToken)
                {
                    tokens.Add((value.ToString(), input[tokenStart..index], tokenStart));
                    value.Clear();
                    inToken = false;
                }

                continue;
            }

            if (!inToken)
            {
                inToken = true;
                tokenStart = index;
            }

            value.Append(character);
        }

        if (!inToken)
        {
            return new TerminalCompletionTokenAnalysis(
                tokens.Select(token => token.Value).ToArray(),
                string.Empty,
                input.Length);
        }

        tokens.Add((value.ToString(), input[tokenStart..], tokenStart));
        var final = tokens[^1];
        return new TerminalCompletionTokenAnalysis(
            tokens.Take(tokens.Count - 1).Select(token => token.Value).ToArray(),
            final.Raw,
            final.Start);
    }
}
