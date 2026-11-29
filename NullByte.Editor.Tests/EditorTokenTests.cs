namespace NullByte.Editor.Tests;

public sealed class EditorTokenTests
{
    [Fact]
    public void Create_ProducesALongHexadecimalValue()
    {
        var token = EditorToken.Create();

        Assert.Equal(64, token.Value.Length);
        Assert.All(token.Value, c => Assert.True(char.IsAsciiHexDigit(c)));
    }

    [Fact]
    public void Create_ProducesADifferentValueEachTime()
    {
        Assert.NotEqual(EditorToken.Create().Value, EditorToken.Create().Value);
    }

    [Fact]
    public void Matches_WithItsOwnValue_IsTrue()
    {
        var token = EditorToken.Create();

        Assert.True(token.Matches(token.Value));
    }

    [Fact]
    public void Matches_WithAnotherTokensValue_IsFalse()
    {
        Assert.False(EditorToken.Create().Matches(EditorToken.Create().Value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("x")]
    public void Matches_WithMissingOrShortInput_IsFalse(string? candidate)
    {
        Assert.False(EditorToken.Create().Matches(candidate));
    }

    [Fact]
    public void Matches_WithTheValueExtended_IsFalse()
    {
        var token = EditorToken.Create();

        Assert.False(token.Matches(token.Value + "0"));
    }
}
