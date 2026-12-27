using NullByte.Presentation.Startup;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows.Media;

namespace NullByte.Presentation.Tests.Startup;

public sealed class MatrixRainElementTests
{
    private const string LegacyAlphabet =
        "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉ" +
        "αβγδεζηθλμπΩΨΣΔ" +
        "∑∆∇∞≈≠±⌘⌬" +
        "0123456789";

    [Fact]
    public void GlyphAlphabet_Default_MatchesFullLegacyAlphabet()
    {
        Assert.Equal(LegacyAlphabet, MatrixRainElement.GlyphAlphabet);
    }

    [Fact]
    public void Defaults_UseGreenRainAtFullDensityWithMultipleStreamsPerColumn()
    {
        var (color, density, streamsPerColumn) = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement();
            return (rain.RainColor, rain.Density, rain.StreamsPerColumn);
        });

        Assert.Equal(Color.FromRgb(0, 255, 94), color);
        Assert.Equal(1d, density);
        Assert.Equal(5, streamsPerColumn);
    }

    [Theory]
    [InlineData(-4, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void StreamsPerColumn_Set_ClampsToAtLeastOne(int assigned, int expected)
    {
        var actual = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement { StreamsPerColumn = assigned };
            return rain.StreamsPerColumn;
        });

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(-1d, 0d)]
    [InlineData(0.35d, 0.35d)]
    [InlineData(2d, 1d)]
    [InlineData(double.NaN, 1d)]
    public void Density_Set_IsClampedToUnitRange(double assigned, double expected)
    {
        var actual = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement { Density = assigned };
            return rain.Density;
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void RainColor_WhenSet_StoresConfiguredColor()
    {
        var configured = Color.FromRgb(0, 180, 255);

        var actual = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement { RainColor = configured };
            return rain.RainColor;
        });

        Assert.Equal(configured, actual);
    }

    [Fact]
    public void WarmUpAsync_Default_CompletesAndMarksElementWarm()
    {
        var (before, after) = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement();
            var wasWarm = rain.IsWarm;
            rain.WarmUpAsync().GetAwaiter().GetResult();
            return (wasWarm, rain.IsWarm);
        });

        Assert.False(before);
        Assert.True(after);
    }

    [Fact]
    public void WarmUpAsync_AfterColorChange_NeedsWarmingAgain()
    {
        var (afterFirst, afterColorChange) = StaTestRunner.Run(() =>
        {
            var rain = new MatrixRainElement();
            rain.WarmUpAsync().GetAwaiter().GetResult();
            var warm = rain.IsWarm;
            rain.RainColor = Color.FromRgb(0, 180, 255);
            return (warm, rain.IsWarm);
        });

        Assert.True(afterFirst);
        Assert.False(afterColorChange);
    }
}
