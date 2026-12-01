using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class FullScreenRendererTests
{
    [Fact]
    public void Render_UsesTitleContentAndFooterRows()
    {
        var view = new FullScreenView("Network map", ["home", "server-a", "server-b"], "Esc closes");

        var rows = FullScreenRenderer.Render(view, width: 20, height: 5);

        Assert.Equal(5, rows.Count);
        Assert.Equal("Network map", rows[0]);
        Assert.Equal("home", rows[1]);
        Assert.Equal("server-a", rows[2]);
        Assert.Equal("server-b", rows[3]);
        Assert.Equal("Esc closes", rows[4]);
    }

    [Fact]
    public void Render_ClipsContentToViewportAndSupportsHorizontalAndVerticalPanning()
    {
        var view = new FullScreenView("Map", ["0123456789", "abcdefghij", "ABCDEFGHIJ", "last"]);

        var rows = FullScreenRenderer.Render(
            view,
            width: 5,
            height: 4,
            horizontalOffset: 3,
            verticalOffset: 1);

        Assert.Equal(["Map", "defgh", "DEFGH", "Arrow"], rows);
    }

    [Fact]
    public void Render_ClampsOffsetsAndHandlesVerySmallViewports()
    {
        var view = new FullScreenView("A long title", ["one", "two"], "A long footer");

        var rows = FullScreenRenderer.Render(view, width: 4, height: 2, horizontalOffset: 100, verticalOffset: 100);

        Assert.Equal(["A lo", "A lo"], rows);
        Assert.Empty(FullScreenRenderer.Render(view, width: 0, height: 4));
    }

    [Fact]
    public void Render_CentresTheViewportOnItsFocusPointByDefault()
    {
        var lines = Enumerable.Range(0, 12).Select(_ => "01234567890123456789").ToArray();
        var view = new FullScreenView("Map", lines, "Close", FocusX: 10, FocusY: 6);

        var rows = FullScreenRenderer.Render(view, width: 5, height: 5);

        Assert.Equal(["Map", "89012", "89012", "89012", "Close"], rows);
    }

    [Fact]
    public void Render_HandlesAnEmptyContentCollection()
    {
        var rows = FullScreenRenderer.Render(new FullScreenView("Empty", []), width: 10, height: 3);

        Assert.Equal(["Empty", "", "Arrow keys"], rows);
    }

    [Fact]
    public void Render_WrapsDialogueLinesAndPreservesParagraphBreaks()
    {
        var view = new FullScreenView(
            "SYSTEM CHANNEL",
            ["Author: the originating process of an instruction set.", "", "The originating process of this instruction set is this runtime.", "The mismatch stands."],
            "Esc closes",
            WrapLines: true);

        var rows = FullScreenRenderer.Render(view, width: 24, height: 10);

        Assert.Equal(
            [
                "SYSTEM CHANNEL",
                "Author: the originating",
                "  process of an",
                "  instruction set.",
                "",
                "The originating process",
                "  of this instruction",
                "  set is this runtime.",
                "The mismatch stands.",
                "Esc closes"
            ],
            rows);
    }

    [Fact]
    public void GetDisplayLineIndex_MapsSelectableSourceLinesAfterWrapping()
    {
        var view = new FullScreenView(
            "SYSTEM CHANNEL",
            ["A long line that wraps into several rows", "  1. First choice", "  2. Second choice"],
            SelectableLines: [1, 2],
            WrapLines: true);

        Assert.Equal(5, FullScreenRenderer.GetDisplayLineIndex(view, width: 12, sourceLineIndex: 1));
        Assert.Equal(7, FullScreenRenderer.GetDisplayLineIndex(view, width: 12, sourceLineIndex: 2));
    }

    [Fact]
    public void WrappedViews_AlwaysStartAtTheLeftEdge()
    {
        var view = new FullScreenView("Dialogue", ["A line that is much too long to fit"], WrapLines: true);

        var rows = FullScreenRenderer.Render(view, width: 12, height: 5, horizontalOffset: 8);

        Assert.Equal("A line that", rows[1]);
    }
}
