using NullByte.Shell.Persistence;

namespace NullByte.Shell.Tests.Persistence;

public sealed class SaveSlotTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("autosave")]
    [InlineData("before_reset")]
    [InlineData("Slot-1")]
    [InlineData("12345678901234567890123456789012")]   // 32 characters is the longest allowed
    public void IsValidName_WithLettersDigitsDashesAndUnderscores_IsTrue(string name)
    {
        Assert.True(SaveSlot.IsValidName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789012345678901234567890123")]   // 33 characters
    [InlineData("has space")]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("dot.name")]
    [InlineData("blåbær")]                              // only ASCII letters are allowed
    public void IsValidName_WithAnythingElse_IsFalse(string? name)
    {
        Assert.False(SaveSlot.IsValidName(name));
    }
}
