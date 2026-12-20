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
}
