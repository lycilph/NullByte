using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class FullScreenControllerTests
{
    private const int Width = 20;
    private const int Height = 10;
    private readonly FullScreenController controller = new();
    private static FullScreenView TallView() => new("Map", Enumerable.Range(0, 20).Select(i => $"line {i}").ToArray());
    private static FullScreenSession NewSession() => new(() => { });
    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    [Fact]
    public async Task Show_ClosesThePreviousSession()
    {
        var first = NewSession();
        controller.Show(TallView(), first);
        controller.Show(TallView(), NewSession());
        Assert.True(first.Closed.IsCompleted);
        Assert.Null(await first.Selection);
        Assert.True(controller.IsActive);
    }

    [Fact]
    public void Hide_OfASessionThatIsNoLongerShowing_IsIgnored()
    {
        var old = NewSession();
        controller.Show(TallView(), old);
        controller.Show(TallView(), NewSession());
        Assert.False(controller.Hide(old));
        Assert.True(controller.IsActive);
    }

    [Fact]
    public async Task Hide_ClosesTheShowingSession()
    {
        var session = NewSession();
        controller.Show(TallView(), session);
        Assert.True(controller.Hide(session));
        Assert.False(controller.IsActive);
        Assert.True(session.Closed.IsCompleted);
        Assert.Null(await session.Selection);
    }

    [Fact]
    public async Task Escape_ClosesTheViewAndCompletesItsSession()
    {
        var session = NewSession();
        controller.Show(TallView(), session);
        Assert.True(controller.HandleKey(Key(ConsoleKey.Escape), Width, Height));
        Assert.False(controller.IsActive);
        Assert.True(session.Closed.IsCompleted);
        Assert.Null(await session.Selection);
    }

    [Fact]
    public void DownArrow_PansOneRowForAStaticView()
    {
        controller.Show(TallView(), NewSession());
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        Assert.Equal(2, controller.VerticalOffset);
    }

    [Fact]
    public void PageDown_StopsAtTheEndOfTheContent()
    {
        controller.Show(TallView(), NewSession());
        controller.HandleKey(Key(ConsoleKey.PageDown), Width, Height);
        controller.HandleKey(Key(ConsoleKey.PageDown), Width, Height);
        controller.HandleKey(Key(ConsoleKey.PageDown), Width, Height);
        Assert.Equal(12, controller.VerticalOffset);
    }

    [Fact]
    public void Home_ResetsBothOffsets()
    {
        controller.Show(TallView(), NewSession());
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        controller.HandleKey(Key(ConsoleKey.Home), Width, Height);
        Assert.Equal(0, controller.HorizontalOffset);
        Assert.Equal(0, controller.VerticalOffset);
    }

    [Fact]
    public void OtherKeys_AreNotUsedByAStaticView()
    {
        controller.Show(TallView(), NewSession());
        Assert.False(controller.HandleKey(Key(ConsoleKey.A), Width, Height));
    }

    [Fact]
    public void UpAndDown_SelectOptionsAndWrapAtBothEnds()
    {
        var session = NewSession();
        controller.Show(new FullScreenView("Menu", ["one", "two", "three"], SelectableLines: [0, 1, 2]), session);
        controller.HandleKey(Key(ConsoleKey.UpArrow), Width, Height);
        Assert.Equal(2, controller.SelectedOptionIndex);
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        Assert.Equal(0, controller.SelectedOptionIndex);
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        Assert.Equal(1, controller.SelectedOptionIndex);
        Assert.Equal(1, controller.HighlightedLine);
    }

    [Theory]
    [InlineData(ConsoleKey.D1, 0)]
    [InlineData(ConsoleKey.D2, 1)]
    [InlineData(ConsoleKey.NumPad9, 8)]
    [InlineData(ConsoleKey.D0, 9)]
    [InlineData(ConsoleKey.NumPad0, 9)]
    public void NumberKeys_SelectTheMatchingOption(ConsoleKey key, int expectedIndex)
    {
        var options = Enumerable.Range(0, 10).Select(i => $"option {i + 1}").ToArray();
        controller.Show(new FullScreenView("Menu", options, SelectableLines: Enumerable.Range(0, 10).ToArray()), NewSession());
        controller.HandleKey(Key(key), Width, Height);
        Assert.Equal(expectedIndex, controller.SelectedOptionIndex);
    }

    [Fact]
    public async Task Enter_CompletesTheSelectionWithoutClosingTheView()
    {
        var session = NewSession();
        controller.Show(new FullScreenView("Menu", ["one", "two"], SelectableLines: [0, 1]), session);
        controller.HandleKey(Key(ConsoleKey.DownArrow), Width, Height);
        controller.HandleKey(Key(ConsoleKey.Enter), Width, Height);

        Assert.True(controller.IsActive);
        Assert.Equal(1, await session.Selection);
        Assert.False(session.Closed.IsCompleted);
    }

    [Fact]
    public async Task UpdatingTheView_PreparesTheSessionForAnotherSelection()
    {
        var session = NewSession();
        controller.Show(new FullScreenView("Menu", ["one", "two"], SelectableLines: [0, 1]), session);
        controller.HandleKey(Key(ConsoleKey.Enter), Width, Height);

        Assert.Equal(0, await session.Selection);

        Assert.True(controller.Update(session, new FullScreenView("Menu", ["next"], SelectableLines: [0])));
        Assert.False(session.Selection.IsCompleted);
        Assert.True(controller.IsActive);
        Assert.Equal(0, controller.SelectedOptionIndex);
    }

    [Fact]
    public void SelectingAnOptionOutsideTheViewport_ScrollsItIntoView()
    {
        var lines = Enumerable.Range(0, 20).Select(i => $"option {i}").ToArray();
        controller.Show(new FullScreenView("Menu", lines, SelectableLines: Enumerable.Range(0, 20).ToArray()), NewSession());
        controller.HandleKey(Key(ConsoleKey.D0), Width, Height);
        Assert.Equal(9, controller.SelectedOptionIndex);
        Assert.True(controller.VerticalOffset > 0);
    }
}
