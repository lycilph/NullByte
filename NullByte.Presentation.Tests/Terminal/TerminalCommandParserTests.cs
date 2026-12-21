using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalCommandParserTests
{
    [Fact]
    public void TryTokenize_WhenInputHasQuotesAndWhitespace_ReturnsTokens()
    {
        var parsed = TerminalCommandParser.TryTokenize("write  \"todo list.txt\"   'get some ram'", out var arguments, out var error);

        Assert.True(parsed);
        Assert.Null(error);
        Assert.Equal(["write", "todo list.txt", "get some ram"], arguments);
    }

    [Fact]
    public void TryTokenize_WhenQuoteIsUnterminated_ReturnsError()
    {
        var parsed = TerminalCommandParser.TryTokenize("write \"unterminated", out var arguments, out var error);

        Assert.False(parsed);
        Assert.Equal("Unterminated quote.", error);
        Assert.Empty(arguments);
    }

    [Fact]
    public void TryTokenize_WhenInputIsOnlyWhitespace_ReturnsNoTokens()
    {
        var parsed = TerminalCommandParser.TryTokenize("   \t  ", out var arguments, out var error);

        Assert.True(parsed);
        Assert.Null(error);
        Assert.Empty(arguments);
    }

    [Fact]
    public void AnalyzeCompletion_WithQuotedArgumentAndFinalToken_ReturnsPrecedingTokensAndRawToken()
    {
        const string input = "write \"todo list.txt\" t";

        var analysis = TerminalCommandParser.AnalyzeCompletion(input);

        Assert.Equal(["write", "todo list.txt"], analysis.PrecedingTokens);
        Assert.Equal("t", analysis.FinalToken);
        Assert.Equal(input.Length - 1, analysis.FinalTokenStart);
    }

    [Fact]
    public void AnalyzeCompletion_WithTrailingWhitespace_ReturnsEmptyFinalTokenAtEnd()
    {
        const string input = "connect ";

        var analysis = TerminalCommandParser.AnalyzeCompletion(input);

        Assert.Equal(["connect"], analysis.PrecedingTokens);
        Assert.Equal(string.Empty, analysis.FinalToken);
        Assert.Equal(input.Length, analysis.FinalTokenStart);
    }

    [Fact]
    public void AnalyzeCompletion_WithEmptyInput_ReturnsNoTokens()
    {
        var analysis = TerminalCommandParser.AnalyzeCompletion(string.Empty);

        Assert.Empty(analysis.PrecedingTokens);
        Assert.Equal(string.Empty, analysis.FinalToken);
        Assert.Equal(0, analysis.FinalTokenStart);
    }
}
