using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class OutputHistoryTests
{
    private const ConsoleColor Green = ConsoleColor.Green;

    [Fact]
    public void SplitLines_NormalizesEveryKindOfLineEnding()
    {
        Assert.Equal(["a", "b", "c", "d"], OutputHistory.SplitLines("a\r\nb\rc\nd"));
    }

    [Fact]
    public void SplitLines_WithNull_ReturnsOneEmptyLine()
    {
        Assert.Equal([string.Empty], OutputHistory.SplitLines(null));
    }

    [Fact]
    public void Add_BeyondTheMaximum_DropsTheOldestLines()
    {
        var history = new OutputHistory(2);

        history.Add("one", Green);
        history.Add("two", Green);
        history.Add("three", Green);

        Assert.Equal(["two", "three"], history.Lines.Select(line => line.Text));
    }

    [Fact]
    public void Constructor_WithoutRoomForALine_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OutputHistory(0));
    }

    [Fact]
    public void BuildVisibleRows_ReturnsTheNewestRowsFirst()
    {
        var history = new OutputHistory(10);
        history.Add("one", Green);
        history.Add("two", ConsoleColor.Cyan);
        history.Add("three", Green);

        var rows = history.BuildVisibleRows(width: 20, height: 2);

        Assert.Equal(["three", "two"], rows.Select(row => row.Text));
        Assert.Equal(ConsoleColor.Cyan, rows[1].Color);
    }

    [Fact]
    public void BuildVisibleRows_WrapsLongLinesAndKeepsTheirEnd()
    {
        var history = new OutputHistory(10);
        history.Add("abcdefg", Green);

        var rows = history.BuildVisibleRows(width: 3, height: 2);

        Assert.Equal(["g", "def"], rows.Select(row => row.Text));
    }

    [Fact]
    public void BuildVisibleRows_KeepsEmptyLines()
    {
        var history = new OutputHistory(10);
        history.Add("a", Green);
        history.Add(string.Empty, Green);

        var rows = history.BuildVisibleRows(width: 10, height: 5);

        Assert.Equal([string.Empty, "a"], rows.Select(row => row.Text));
    }

    [Fact]
    public void BuildVisibleRows_WithNoHeight_ReturnsNothing()
    {
        var history = new OutputHistory(10);
        history.Add("a", Green);

        Assert.Empty(history.BuildVisibleRows(width: 10, height: 0));
    }
}
