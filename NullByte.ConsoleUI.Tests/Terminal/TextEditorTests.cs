using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class TextEditorTests
{
    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    private static ConsoleKeyInfo Ctrl(ConsoleKey key) => new('\0', key, false, false, true);

    private static void Type(TextEditor editor, string text)
    {
        foreach (var character in text)
            editor.HandleKey(new ConsoleKeyInfo(character, 0, false, false, false));
    }

    [Fact]
    public async Task Exit_WithoutChanges_KeepsTheOriginalText()
    {
        var editor = new TextEditor("a.cx", "hello");

        editor.HandleKey(Ctrl(ConsoleKey.X));

        Assert.True(editor.IsFinished);
        Assert.Equal("hello", await editor.Completed);
    }

    [Fact]
    public async Task Exit_WithoutChanges_OnBlankText_GivesAnEmptyText()
    {
        var editor = new TextEditor("a.cx", "  \n ");

        editor.HandleKey(Ctrl(ConsoleKey.X));

        Assert.Equal(string.Empty, await editor.Completed);
    }

    [Fact]
    public async Task Exit_AfterChanges_AsksAndKeepsTheEditedTextOnYes()
    {
        var editor = new TextEditor("a.cx", "a");
        Type(editor, "b");

        editor.HandleKey(Ctrl(ConsoleKey.X));
        Assert.False(editor.IsFinished);
        Assert.Equal("Save modified buffer? (Y)es / (N)o / (C)ancel", editor.Status);

        editor.HandleKey(Key(ConsoleKey.Y));

        Assert.Equal("ba", await editor.Completed);
    }

    [Fact]
    public async Task Exit_AfterChanges_DiscardsThemOnNo()
    {
        var editor = new TextEditor("a.cx", "a");
        Type(editor, "b");

        editor.HandleKey(Ctrl(ConsoleKey.X));
        editor.HandleKey(Key(ConsoleKey.N));

        Assert.Equal("a", await editor.Completed);
    }

    [Fact]
    public void Exit_AfterChanges_AnyOtherKeyCancelsTheQuestion()
    {
        var editor = new TextEditor("a.cx", "a");
        Type(editor, "b");

        editor.HandleKey(Ctrl(ConsoleKey.X));
        editor.HandleKey(Key(ConsoleKey.C));

        Assert.False(editor.IsFinished);
        Assert.Equal("[ Cancelled ]", editor.Status);
    }

    [Fact]
    public async Task WriteOut_MakesTheCurrentTextTheOneThatSurvivesADiscard()
    {
        var editor = new TextEditor("a.cx", "a");
        Type(editor, "b");

        editor.HandleKey(Ctrl(ConsoleKey.O));
        Assert.False(editor.Buffer.IsDirty);
        Assert.Equal("[ Wrote 1 lines to a.cx ]", editor.Status);

        Type(editor, "c");
        editor.HandleKey(Ctrl(ConsoleKey.X));
        editor.HandleKey(Key(ConsoleKey.N));

        Assert.Equal("ba", await editor.Completed);
    }

    [Fact]
    public void Clear_NeedsAYes()
    {
        var editor = new TextEditor("a.cx", "abc");

        editor.HandleKey(Ctrl(ConsoleKey.C));
        editor.HandleKey(Key(ConsoleKey.N));
        Assert.Equal("abc", editor.Buffer.Text);
        Assert.Equal("[ Cancelled ]", editor.Status);

        editor.HandleKey(Ctrl(ConsoleKey.C));
        editor.HandleKey(Key(ConsoleKey.Y));
        Assert.Equal(string.Empty, editor.Buffer.Text);
        Assert.Equal("[ Buffer cleared ]", editor.Status);
    }

    [Fact]
    public void TypingAfterAMessage_ClearsIt()
    {
        var editor = new TextEditor("a.cx", "a");
        editor.HandleKey(Ctrl(ConsoleKey.O));

        Type(editor, "x");

        Assert.Equal(string.Empty, editor.Status);
    }

    [Fact]
    public async Task Cancel_CancelsTheTask()
    {
        var editor = new TextEditor("a.cx", "a");

        editor.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => editor.Completed);
    }

    [Fact]
    public void Constructor_WithoutAFilename_Throws()
    {
        Assert.Throws<ArgumentException>(() => new TextEditor(string.Empty, "a"));
    }
}
