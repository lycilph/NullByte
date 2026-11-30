using NSubstitute;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class LineEditorTests
{
    private readonly List<string> submitted = [];
    private readonly List<string> echoed = [];
    private readonly LineEditor editor;

    public LineEditorTests()
    {
        editor = new LineEditor("$ ", new InputHistory(), submitted.Add, echoed.Add);
    }

    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    private void Type(string text)
    {
        foreach (var character in text)
            editor.HandleKey(new ConsoleKeyInfo(character, 0, false, false, false));
    }

    [Fact]
    public void Typing_InsertsAtTheCursor()
    {
        Type("ac");
        editor.HandleKey(Key(ConsoleKey.LeftArrow));
        Type("b");

        Assert.Equal("abc", editor.Text);
        Assert.Equal(2, editor.CursorIndex);
    }

    [Fact]
    public void Backspace_RemovesTheCharacterBeforeTheCursor()
    {
        Type("abc");

        Assert.True(editor.HandleKey(Key(ConsoleKey.Backspace)));

        Assert.Equal("ab", editor.Text);
    }

    [Fact]
    public void Backspace_AtTheStart_ChangesNothing()
    {
        Assert.False(editor.HandleKey(Key(ConsoleKey.Backspace)));
    }

    [Fact]
    public void Delete_RemovesTheCharacterUnderTheCursor()
    {
        Type("abc");
        editor.HandleKey(Key(ConsoleKey.Home));

        editor.HandleKey(Key(ConsoleKey.Delete));

        Assert.Equal("bc", editor.Text);
        Assert.Equal(0, editor.CursorIndex);
    }

    [Fact]
    public void HomeAndEnd_MoveTheCursorToTheEnds()
    {
        Type("abc");

        editor.HandleKey(Key(ConsoleKey.Home));
        Assert.Equal(0, editor.CursorIndex);

        editor.HandleKey(Key(ConsoleKey.End));
        Assert.Equal(3, editor.CursorIndex);
    }

    [Fact]
    public void Enter_SubmitsEchoesAndClearsTheLine()
    {
        Type("scan");

        editor.HandleKey(Key(ConsoleKey.Enter));

        Assert.Equal(["scan"], submitted);
        Assert.Equal(["$ scan"], echoed);
        Assert.Equal(string.Empty, editor.Text);
        Assert.Equal(0, editor.CursorIndex);
    }

    [Fact]
    public void Enter_OnABlankLine_SubmitsNothing()
    {
        Type("  ");

        editor.HandleKey(Key(ConsoleKey.Enter));

        Assert.Empty(submitted);
        Assert.Empty(echoed);
        Assert.Equal(string.Empty, editor.Text);
    }

    [Fact]
    public void UpAndDown_WalkThroughEarlierInputAndBackToTheDraft()
    {
        Type("first");
        editor.HandleKey(Key(ConsoleKey.Enter));
        Type("second");
        editor.HandleKey(Key(ConsoleKey.Enter));
        Type("draft");

        editor.HandleKey(Key(ConsoleKey.UpArrow));
        Assert.Equal("second", editor.Text);

        editor.HandleKey(Key(ConsoleKey.UpArrow));
        Assert.Equal("first", editor.Text);

        editor.HandleKey(Key(ConsoleKey.DownArrow));
        editor.HandleKey(Key(ConsoleKey.DownArrow));
        Assert.Equal("draft", editor.Text);
    }

    [Fact]
    public void Escape_ClearsTheLine()
    {
        Type("abc");

        Assert.True(editor.HandleKey(Key(ConsoleKey.Escape)));

        Assert.Equal(string.Empty, editor.Text);
    }

    [Fact]
    public void Disabling_ThrowsAwayWhatWasTyped()
    {
        Type("abc");

        editor.SetEnabled(false);

        Assert.False(editor.IsEnabled);
        Assert.Equal(string.Empty, editor.Text);
    }

    [Fact]
    public void Tab_WithoutAProvider_ChangesNothing()
    {
        Type("s");

        Assert.False(editor.HandleKey(Key(ConsoleKey.Tab)));
    }

    [Fact]
    public void Tab_ExtendsTheInputToTheCompletion()
    {
        editor.CompletionProvider = ProviderReturning(new CompletionResult(0, 2, "scan", ["scan"]));
        Type("sc");

        Assert.True(editor.HandleKey(Key(ConsoleKey.Tab)));

        Assert.Equal("scan", editor.Text);
        Assert.Equal(4, editor.CursorIndex);
    }

    [Fact]
    public void Tab_WhenNothingMoreCanBeTyped_ListsTheCandidates()
    {
        editor.CompletionProvider = ProviderReturning(new CompletionResult(0, 1, "s", ["scan", "sell"]));
        Type("s");

        Assert.True(editor.HandleKey(Key(ConsoleKey.Tab)));

        Assert.Equal("s", editor.Text);
        Assert.Equal(["$ s", "scan  sell"], echoed);
    }

    private static ICompletionProvider ProviderReturning(CompletionResult result)
    {
        var provider = Substitute.For<ICompletionProvider>();
        provider.Complete(Arg.Any<string>(), Arg.Any<int>()).Returns(result);
        return provider;
    }
}
