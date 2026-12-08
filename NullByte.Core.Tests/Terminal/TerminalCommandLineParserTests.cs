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
        var result = parser.Parse("say \"the \\\"backup\\\" server\"");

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

    [Fact]
    public void ParseForCompletion_PartialCommand_ReturnsActiveTokenAndReplacementRange()
    {
        const string input = "ha";

        var result = parser.ParseForCompletion(input, input.Length);

        Assert.Equal(new[] { "ha" }, result.Arguments);
        Assert.Equal(0, result.CurrentArgumentIndex);
        Assert.Equal(0, result.ReplacementStart);
        Assert.Equal(2, result.ReplacementLength);
        Assert.Null(result.QuoteCharacter);
    }

    [Fact]
    public void ParseForCompletion_TrailingWhitespace_ReturnsEmptyNextArgument()
    {
        const string input = "hack ";

        var result = parser.ParseForCompletion(input, input.Length);

        Assert.Equal(new[] { "hack", string.Empty }, result.Arguments);
        Assert.Equal(1, result.CurrentArgumentIndex);
        Assert.Equal(input.Length, result.ReplacementStart);
        Assert.Equal(0, result.ReplacementLength);
    }

    [Fact]
    public void ParseForCompletion_UnclosedDoubleQuote_AcceptsPartialArgument()
    {
        const string input = "hack \"backup";

        var result = parser.ParseForCompletion(input, input.Length);

        Assert.Equal(new[] { "hack", "backup" }, result.Arguments);
        Assert.Equal(1, result.CurrentArgumentIndex);
        Assert.Equal(5, result.ReplacementStart);
        Assert.Equal(7, result.ReplacementLength);
        Assert.Equal('"', result.QuoteCharacter);
    }

    [Fact]
    public void ParseForCompletion_CaretAtEndOfEscapedArgument_AcceptsTrailingEscape()
    {
        const string input = "hack backup\\";

        var result = parser.ParseForCompletion(input, input.Length);

        Assert.Equal(new[] { "hack", "backup" }, result.Arguments);
        Assert.Equal(1, result.CurrentArgumentIndex);
    }

    [Fact]
    public void ParseForCompletion_CaretBeforeRemainingInput_OnlyParsesPrefix()
    {
        const string input = "hack foodnstuff";

        var result = parser.ParseForCompletion(input, 7);

        Assert.Equal(new[] { "hack", "fo" }, result.Arguments);
        Assert.Equal(1, result.CurrentArgumentIndex);
        Assert.Equal(5, result.ReplacementStart);
        Assert.Equal(2, result.ReplacementLength);
    }
}
