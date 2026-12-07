using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandLineParserTests
{
    private readonly TerminalCommandLineParser parser = new();

    [Fact]
    public void Parse_WhitespaceSeparatedInput_ReturnsArguments()
    {
        var result = parser.Parse("hack foodnstuff");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "hack", "foodnstuff" }, result.Arguments);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void Parse_DoubleQuotedArgument_PreservesEmbeddedWhitespace()
    {
        var result = parser.Parse("connect \"backup server\"");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "connect", "backup server" }, result.Arguments);
    }

    [Fact]
    public void Parse_SingleQuotedArgument_PreservesEmbeddedWhitespace()
    {
        var result = parser.Parse("connect 'backup server'");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "connect", "backup server" }, result.Arguments);
    }

    [Fact]
    public void Parse_EmptyQuotedArgument_PreservesEmptyArgument()
    {
        var result = parser.Parse("command \"\"");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "command", string.Empty }, result.Arguments);
    }

    [Fact]
    public void Parse_EscapedWhitespaceOutsideQuotes_PreservesWhitespaceInArgument()
    {
        var result = parser.Parse("connect backup\\ server");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "connect", "backup server" }, result.Arguments);
    }

    [Fact]
    public void Parse_EscapedQuoteInsideDoubleQuotes_PreservesQuote()
    {
        var result = parser.Parse("say \"the \\"backup\\" server\"");

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "say", "the \"backup\" server" }, result.Arguments);
    }

    [Fact]
    public void Parse_UnclosedSingleQuote_ReturnsFailure()
    {
        var result = parser.Parse("connect 'backup server");

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Arguments);
        Assert.Contains("single quoted argument", result.ErrorMessage);
    }

    [Fact]
    public void Parse_UnclosedDoubleQuote_ReturnsFailure()
    {
        var result = parser.Parse("connect \"backup server");

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Arguments);
        Assert.Contains("double quoted argument", result.ErrorMessage);
    }

    [Fact]
    public void Parse_TrailingEscape_ReturnsFailure()
    {
        var result = parser.Parse("connect backup\\");

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Arguments);
        Assert.Contains("escape character", result.ErrorMessage);
    }

    [Fact]
    public void Parse_WhitespaceOnlyInput_ReturnsNoArguments()
    {
        var result = parser.Parse("  \t ");

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Arguments);
    }
}
