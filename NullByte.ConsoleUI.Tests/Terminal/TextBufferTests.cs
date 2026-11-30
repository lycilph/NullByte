using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class TextBufferTests
{
    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    private static void Type(TextBuffer buffer, string text)
    {
        foreach (var character in text)
            buffer.HandleKey(new ConsoleKeyInfo(character, 0, false, false, false));
    }

    [Fact]
    public void Constructor_SplitsOnBothKindsOfNewline()
    {
        var buffer = new TextBuffer("a\r\nb\nc");

        Assert.Equal(["a", "b", "c"], buffer.Lines);
        Assert.Equal("a\nb\nc", buffer.Text);
        Assert.False(buffer.IsDirty);
    }

    [Fact]
    public void Constructor_WithNoText_HasOneEmptyLine()
    {
        Assert.Equal([string.Empty], new TextBuffer(null).Lines);
    }

    [Fact]
    public void Typing_InsertsAtTheCursorAndMarksTheBufferDirty()
    {
        var buffer = new TextBuffer("ac");
        buffer.HandleKey(Key(ConsoleKey.RightArrow));

        Type(buffer, "b");

        Assert.Equal("abc", buffer.Text);
        Assert.Equal(2, buffer.CursorX);
        Assert.True(buffer.IsDirty);
    }

    [Fact]
    public void Enter_SplitsTheLineAtTheCursor()
    {
        var buffer = new TextBuffer("abcd");
        buffer.HandleKey(Key(ConsoleKey.RightArrow));
        buffer.HandleKey(Key(ConsoleKey.RightArrow));

        buffer.HandleKey(Key(ConsoleKey.Enter));

        Assert.Equal(["ab", "cd"], buffer.Lines);
        Assert.Equal((0, 1), (buffer.CursorX, buffer.CursorY));
    }

    [Fact]
    public void Backspace_AtTheStartOfALine_MergesItIntoThePreviousOne()
    {
        var buffer = new TextBuffer("ab\ncd");
        buffer.HandleKey(Key(ConsoleKey.DownArrow));
        buffer.HandleKey(Key(ConsoleKey.Home));

        buffer.HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal(["abcd"], buffer.Lines);
        Assert.Equal((2, 0), (buffer.CursorX, buffer.CursorY));
    }

    [Fact]
    public void Delete_AtTheEndOfALine_PullsUpTheNextOne()
    {
        var buffer = new TextBuffer("ab\ncd");
        buffer.HandleKey(Key(ConsoleKey.End));

        buffer.HandleKey(Key(ConsoleKey.Delete));

        Assert.Equal(["abcd"], buffer.Lines);
    }

    [Fact]
    public void Arrows_WrapBetweenLinesAndClampToTheLineLength()
    {
        var buffer = new TextBuffer("abcdef\nx");
        buffer.HandleKey(Key(ConsoleKey.End));

        // Moving down clamps the column to the shorter line.
        buffer.HandleKey(Key(ConsoleKey.DownArrow));
        Assert.Equal((1, 1), (buffer.CursorX, buffer.CursorY));

        // Right at the end of the last line has nowhere to go.
        buffer.HandleKey(Key(ConsoleKey.RightArrow));
        Assert.Equal((1, 1), (buffer.CursorX, buffer.CursorY));
        
        // Left at the start of a line wraps to the end of the previous one, and Right wraps back.
        buffer.HandleKey(Key(ConsoleKey.Home));
        buffer.HandleKey(Key(ConsoleKey.LeftArrow));
        Assert.Equal((6, 0), (buffer.CursorX, buffer.CursorY));
        
        buffer.HandleKey(Key(ConsoleKey.RightArrow));
        Assert.Equal((0, 1), (buffer.CursorX, buffer.CursorY));
    }

    [Fact]
    public void Tab_InsertsTwoSpaces()
    {
        var buffer = new TextBuffer("x");

        buffer.HandleKey(Key(ConsoleKey.Tab));

        Assert.Equal("  x", buffer.Text);
        Assert.Equal(2, buffer.CursorX);
    }

    [Fact]
    public void Clear_LeavesOneEmptyLineAndMarksTheBufferDirty()
    {
        var buffer = new TextBuffer("a\nb");

        buffer.Clear();

        Assert.Equal([string.Empty], buffer.Lines);
        Assert.True(buffer.IsDirty);
        Assert.Equal((0, 0), (buffer.CursorX, buffer.CursorY));
    }

    [Fact]
    public void Fit_ScrollsTheViewToKeepTheCursorInside()
    {
        var buffer = new TextBuffer(string.Join('\n', Enumerable.Repeat("x", 10)));

        for (var i = 0; i < 6; i++)
            buffer.HandleKey(Key(ConsoleKey.DownArrow));

        buffer.Fit(viewWidth: 10, viewHeight: 3);

        Assert.Equal(4, buffer.ScrollY);

        for (var i = 0; i < 6; i++)
            buffer.HandleKey(Key(ConsoleKey.UpArrow));

        buffer.Fit(viewWidth: 10, viewHeight: 3);

        Assert.Equal(0, buffer.ScrollY);
    }
}
