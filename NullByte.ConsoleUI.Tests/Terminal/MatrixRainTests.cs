using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class MatrixRainTests
{
    [Fact]
    public void RenderFrame_returns_the_requested_dimensions()
    {
        var rain = new MatrixRain(new Random(42));
        var rows = rain.RenderFrame(60, 20);

        Assert.Equal(20, rows.Count);
        Assert.All(rows, row => Assert.Equal(60, row.Length));
    }

    [Fact]
    public void RenderFrame_uses_a_high_number_of_stream_columns()
    {
        var rain = new MatrixRain(new Random(42));
        var rows = rain.RenderFrame(80, 24);
        var occupiedColumns = Enumerable.Range(0, 80)
            .Count(column => rows.Any(row => row[column] != ' '));

        Assert.InRange(occupiedColumns, 45, 75);
    }

    [Fact]
    public void RenderFrame_fades_trails_behind_the_leading_glyphs()
    {
        var rain = new MatrixRain(new Random(42));
        var rows = rain.RenderFrame(200, 50);
        var columnsWithFadedTrails = Enumerable.Range(0, 200).Count(column =>
        {
            var occupiedRows = Enumerable.Range(0, 50)
                .Where(row => rows[row][column] != ' ')
                .ToArray();

            return occupiedRows.Length > 2
                && occupiedRows[^1] - occupiedRows[0] + 1 > occupiedRows.Length;
        });

        Assert.True(columnsWithFadedTrails > 0);
    }

    [Fact]
    public void RenderFrame_is_repeatable_with_the_same_random_seed()
    {
        var first = new MatrixRain(new Random(42));
        var second = new MatrixRain(new Random(42));

        for (var frame = 0; frame < 30; frame++)
            Assert.Equal(first.RenderFrame(80, 24), second.RenderFrame(80, 24));
    }

    [Fact]
    public void RenderFrame_advances_streams_on_each_frame_by_default()
    {
        var rain = new MatrixRain(new Random(42));
        var first = rain.RenderFrame(80, 24);
        var second = rain.RenderFrame(80, 24);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void RenderFrame_handles_terminal_resizing()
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
    public void RenderFrame_returns_no_rows_for_invalid_dimensions(int width, int height)
    {
        var rain = new MatrixRain(new Random(42));
        Assert.Empty(rain.RenderFrame(width, height));
    }
}
