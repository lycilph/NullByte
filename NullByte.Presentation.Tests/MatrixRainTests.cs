using NullByte.Presentation.Views.Startup;
using NullByte.Views.Startup;

namespace NullByte.Presentation.Tests;

public sealed class MatrixRainTests
{
    [Fact]
    public void RenderFrame_ReturnsRequestedDimensions()
    {
        var rain = new MatrixRain(new Random(42));

        var frame = rain.RenderFrame(60, 20);

        Assert.Equal(20, frame.Count);
        Assert.All(frame, row => Assert.Equal(60, row.Length));
    }

    [Fact]
    public void RenderFrame_UsesDenseStreamColumns()
    {
        var rain = new MatrixRain(new Random(42));

        var frame = rain.RenderFrame(80, 24);

        var occupiedColumns = Enumerable.Range(0, 80)
            .Count(column => frame.Any(row => row[column].Intensity > 0));

        Assert.InRange(occupiedColumns, 45, 75);
    }

    [Fact]
    public void RenderFrame_FadesTrailsWithProgressivelyDarkerCharacters()
    {
        var rain = new MatrixRain(new Random(42));
        var frame = rain.RenderFrame(200, 50);

        var columnsWithGradient = Enumerable.Range(0, 200).Count(column =>
        {
            var visible = Enumerable.Range(0, 50)
                .Where(row => frame[row][column].Intensity > 0)
                .Select(row => (Row: row, Intensity: frame[row][column].Intensity))
                .ToArray();

            return Enumerable.Range(0, Math.Max(0, visible.Length - 2)).Any(index =>
                visible[index].Row == visible[index + 1].Row - 1
                && visible[index + 1].Row == visible[index + 2].Row - 1
                && visible[index].Intensity < visible[index + 1].Intensity
                && visible[index + 1].Intensity < visible[index + 2].Intensity);
        });

        Assert.True(columnsWithGradient > 0);
    }

    [Fact]
    public void RenderFrame_IsRepeatableWithTheSameRandomSeed()
    {
        var first = new MatrixRain(new Random(42));
        var second = new MatrixRain(new Random(42));

        for (var index = 0; index < 30; index++)
        {
            var firstFrame = first.RenderFrame(80, 24).SelectMany(row => row).ToArray();
            var secondFrame = second.RenderFrame(80, 24).SelectMany(row => row).ToArray();

            Assert.True(firstFrame.SequenceEqual(secondFrame));
        }
    }

    [Fact]
    public void RenderFrame_AdvancesStreamsOnEachFrame()
    {
        var rain = new MatrixRain(new Random(42));

        var first = rain.RenderFrame(80, 24).SelectMany(row => row).ToArray();
        var second = rain.RenderFrame(80, 24).SelectMany(row => row).ToArray();

        Assert.False(first.SequenceEqual(second));
    }

    [Fact]
    public void RenderFrame_HandlesResizing()
    {
        var rain = new MatrixRain(new Random(42));
        _ = rain.RenderFrame(80, 24);

        var resized = rain.RenderFrame(42, 12);

        Assert.Equal(12, resized.Count);
        Assert.All(resized, row => Assert.Equal(42, row.Length));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    [InlineData(10, -1)]
    public void RenderFrame_ReturnsNoRowsForInvalidDimensions(int width, int height)
    {
        var rain = new MatrixRain(new Random(42));

        Assert.Empty(rain.RenderFrame(width, height));
    }
}
