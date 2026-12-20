using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalCompletionTokenizerTests
{
    [Fact]
    public void Analyze_WithQuotedArgumentAndFinalToken_ReturnsPrecedingTokensAndRawToken()
    {
        const string input = "write \"todo list.txt\" t";

        var analysis = TerminalCompletionTokenizer.Analyze(input);

        Assert.Equal(["write", "todo list.txt"], analysis.PrecedingTokens);
        Assert.Equal("t", analysis.FinalToken);
        Assert.Equal(input.Length - 1, analysis.FinalTokenStart);
    }

    [Fact]
    public void Analyze_WithTrailingWhitespace_ReturnsEmptyFinalTokenAtEnd()
    {
        const string input = "connect ";

        var analysis = TerminalCompletionTokenizer.Analyze(input);

        Assert.Equal(["connect"], analysis.PrecedingTokens);
        Assert.Equal(string.Empty, analysis.FinalToken);
        Assert.Equal(input.Length, analysis.FinalTokenStart);
    }

    [Fact]
    public void Analyze_WithEmptyInput_ReturnsNoTokens()
    {
        var analysis = TerminalCompletionTokenizer.Analyze(string.Empty);

        Assert.Empty(analysis.PrecedingTokens);
        Assert.Equal(string.Empty, analysis.FinalToken);
        Assert.Equal(0, analysis.FinalTokenStart);
    }
}
