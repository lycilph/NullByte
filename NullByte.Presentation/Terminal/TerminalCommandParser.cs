using System.Text;

namespace NullByte.Presentation.Terminal;

public sealed record TerminalCompletionTokenAnalysis(
    IReadOnlyList<string> PrecedingTokens,
    string FinalToken,
    int FinalTokenStart);

public static class TerminalCommandParser
{
    public static bool TryTokenize(string input, out IReadOnlyList<string> arguments, out string? error)
    {
        ArgumentNullException.ThrowIfNull(input);

        arguments = [];
        error = null;

        var scan = Scan(input);
        if (scan.HasUnterminatedQuote)
        {
            error = "Unterminated quote.";
            return false;
        }

        arguments = scan.Tokens.Select(token => token.Value).ToArray();
        return true;
    }

    public static TerminalCompletionTokenAnalysis AnalyzeCompletion(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var scan = Scan(input);
        if (!scan.EndsWithToken)
        {
            return new TerminalCompletionTokenAnalysis(
                scan.Tokens.Select(token => token.Value).ToArray(),
                string.Empty,
                input.Length);
        }

        var final = scan.Tokens[^1];
        return new TerminalCompletionTokenAnalysis(
            scan.Tokens.Take(scan.Tokens.Count - 1).Select(token => token.Value).ToArray(),
            final.Raw,
            final.Start);
    }

    private static ScanResult Scan(string input)
    {
        var tokens = new List<ScannedToken>();
        var current = new StringBuilder();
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
                    current.Append(character);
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
                    tokens.Add(new ScannedToken(current.ToString(), input[tokenStart..index], tokenStart));
                    current.Clear();
                    inToken = false;
                }

                continue;
            }

            if (!inToken)
            {
                inToken = true;
                tokenStart = index;
            }

            current.Append(character);
        }

        var hasUnterminatedQuote = quote is not null;
        if (inToken)
            tokens.Add(new ScannedToken(current.ToString(), input[tokenStart..], tokenStart));

        return new ScanResult(tokens, inToken, hasUnterminatedQuote);
    }

    private readonly record struct ScannedToken(string Value, string Raw, int Start);

    private readonly record struct ScanResult(
        IReadOnlyList<ScannedToken> Tokens,
        bool EndsWithToken,
        bool HasUnterminatedQuote);
}
