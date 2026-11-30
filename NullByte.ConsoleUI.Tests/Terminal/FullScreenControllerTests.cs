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
    public void Show_ClosesThePreviousSession()
    {
        var first = NewSession();
        controller.Show(TallView(), first);

        controller.Show(TallView(), NewSession());

        Assert.True(first.Closed.IsCompleted);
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
    public void Hide_ClosesTheShowingSession()
    {
        var session = NewSession();
        controller.Show(TallView(), session);

        Assert.True(controller.Hide(session));

        Assert.False(controller.IsActive);
        Assert.True(session.Closed.IsCompleted);
    }

    [Fact]
    public void Escape_ClosesTheViewAndCompletesItsSession()
    {
        var session = NewSession();
        controller.Show(TallView(), session);

        Assert.True(controller.HandleKey(Key(ConsoleKey.Escape), Width, Height));

        Assert.False(controller.IsActive);
        Assert.True(session.Closed.IsCompleted);
    }

    [Fact]
    public void DownArrow_PansOneRow()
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

        // 20 lines in 8 content rows leaves 12 to scroll.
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
    public void OtherKeys_AreNotUsed()
    {
        controller.Show(TallView(), NewSession());

        Assert.False(controller.HandleKey(Key(ConsoleKey.A), Width, Height));
    }
}
