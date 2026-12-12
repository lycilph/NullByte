using NullByte.Presentation.Views.Startup;

namespace NullByte.Presentation.Tests;

public sealed class MatrixRainTests
{
    [Fact]
    public void Resize_CreatesStreamsAcrossColumns()
    {
        var field = new MatrixRainField(new Random(42));

        field.Resize(50, 20);

        Assert.Equal(50, field.Columns);
        Assert.InRange(field.Streams.Count, 300, 350);
        Assert.All(field.Streams, stream =>
        {
            Assert.InRange(stream.Column, 0, 49);
            Assert.InRange(stream.Length, 5, 11);
            Assert.Equal(stream.Length, stream.Glyphs.Length);
        });
    }

    [Fact]
    public void Resize_SameColumnCount_KeepsExistingStreams()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(10, 20);
        var before = field.Streams.ToArray();

        field.Resize(10, 40);

        Assert.Same(before[0], field.Streams[0]);
        Assert.Equal(before.Length, field.Streams.Count);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    [InlineData(10, -1)]
    public void Resize_InvalidDimensions_HasNoStreams(int columns, int rows)
    {
        var field = new MatrixRainField(new Random(42));

        field.Resize(columns, rows);

        Assert.Equal(0, field.Columns);
        Assert.Empty(field.Streams);
    }

    [Fact]
    public void Advance_ElapsedTime_MovesHeadsDownContinuously()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(10, 20);
        var stream = field.Streams.First(candidate => candidate.HeadYCells is >= 0 and <= 5);
        var before = stream.HeadYCells;

        field.Advance(0.06, viewportRows: 20);

        Assert.Equal(before + 1, stream.HeadYCells, precision: 6);
    }

    [Fact]
    public void Advance_ZeroElapsed_DoesNotMoveStreams()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(10, 20);
        var before = field.Streams.Select(stream => stream.HeadYCells).ToArray();

        var advance = field.Advance(0, viewportRows: 20);

        Assert.Empty(advance.Respawned);
        Assert.Empty(advance.GlyphsChanged);
        Assert.Equal(before, field.Streams.Select(stream => stream.HeadYCells));
    }

    [Fact]
    public void Advance_StreamLeavesViewport_RespawnsAboveViewport()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(5, 10);

        var advance = field.Advance(10, viewportRows: 10);

        Assert.NotEmpty(advance.Respawned);
        Assert.All(advance.Respawned, stream => Assert.True(stream.HeadYCells < 0));
        Assert.DoesNotContain(advance.Respawned[0], advance.GlyphsChanged);
    }

    [Fact]
    public void Advance_GlyphTimerElapses_RerollsGlyphCharacters()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(5, 20);
        var before = field.Streams.Select(stream => stream.Glyphs.Select(cell => cell.Character).ToArray()).ToArray();

        var advance = field.Advance(0.5, viewportRows: 100);

        Assert.NotEmpty(advance.GlyphsChanged);
        Assert.Empty(advance.Respawned);
        var changed = field.Streams.Zip(before).Count(pair =>
            !pair.First.Glyphs.Select(cell => cell.Character).SequenceEqual(pair.Second));
        Assert.True(changed > 0);
    }

    [Fact]
    public void Glyphs_HeadIsBrighterThanTail()
    {
        var field = new MatrixRainField(new Random(42));
        field.Resize(5, 20);

        var stream = field.Streams[0];

        Assert.True(stream.Glyphs[0].Intensity > stream.Glyphs[^1].Intensity);
        Assert.True(stream.Glyphs[0].Intensity <= 160);
    }

    [Fact]
    public void Advance_SameSeed_ProducesSameStreams()
    {
        var first = new MatrixRainField(new Random(42));
        var second = new MatrixRainField(new Random(42));
        first.Resize(12, 24);
        second.Resize(12, 24);

        first.Advance(0.5, viewportRows: 24);
        second.Advance(0.5, viewportRows: 24);

        Assert.Equal(first.Streams.Count, second.Streams.Count);
        for (var index = 0; index < first.Streams.Count; index++)
        {
            Assert.Equal(first.Streams[index].HeadYCells, second.Streams[index].HeadYCells);
            Assert.Equal(first.Streams[index].Glyphs, second.Streams[index].Glyphs);
        }
    }
}
