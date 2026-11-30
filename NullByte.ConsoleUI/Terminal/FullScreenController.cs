namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The full-screen view that is showing (if any) and how far it has been panned.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only.
/// </remarks>
internal sealed class FullScreenController
{
    private FullScreenSession? session;
    private FullScreenView? view;

    public bool IsActive => view is not null;

    public FullScreenView? View => view;

    /// <summary>Gets the horizontal offset, or null to let the view's focus decide.</summary>
    public int? HorizontalOffset { get; private set; }

    /// <summary>Gets the vertical offset, or null to let the view's focus decide.</summary>
    public int? VerticalOffset { get; private set; }

    /// <summary>Shows a view. A view that was already showing is closed.</summary>
    public void Show(FullScreenView newView, FullScreenSession newSession)
    {
        session?.Complete();
        session = newSession;
        view = newView;
        HorizontalOffset = null;
        VerticalOffset = null;
    }

    /// <summary>Closes the view of <paramref name="target"/>. A session that is no longer showing is ignored.</summary>
    /// <returns>Whether a view was closed.</returns>
    public bool Hide(FullScreenSession target)
    {
        if (!ReferenceEquals(session, target))
            return false;

        Close();
        return true;
    }

    /// <summary>Closes whatever is showing, completing its session.</summary>
    public void Close()
    {
        var closing = session;
        session = null;
        view = null;
        closing?.Complete();
    }

    /// <summary>Applies a key: Escape closes, the navigation keys pan. Returns whether the key was used.</summary>
    public bool HandleKey(ConsoleKeyInfo key, int usableWidth, int height)
    {
        if (view is null)
            return false;

        var offsets = FullScreenRenderer.GetOffsets(view, usableWidth, height, HorizontalOffset, VerticalOffset);
        var left = offsets.Horizontal;
        var top = offsets.Vertical;
        HorizontalOffset = left;
        VerticalOffset = top;

        var maxLeft = Math.Max(0, (view.Lines.Count == 0 ? 0 : view.Lines.Max(line => line.Length)) - usableWidth);
        var maxTop = Math.Max(0, view.Lines.Count - Math.Max(0, height - 2));
        var page = Math.Max(1, height - 2);

        switch (key.Key)
        {
            case ConsoleKey.Escape:
                Close();
                return true;

            case ConsoleKey.LeftArrow:
                HorizontalOffset = Math.Max(0, left - 1);
                return true;

            case ConsoleKey.RightArrow:
                HorizontalOffset = Math.Min(maxLeft, left + 1);
                return true;

            case ConsoleKey.UpArrow:
                VerticalOffset = Math.Max(0, top - 1);
                return true;

            case ConsoleKey.DownArrow:
                VerticalOffset = Math.Min(maxTop, top + 1);
                return true;

            case ConsoleKey.PageUp:
                VerticalOffset = Math.Max(0, top - page);
                return true;

            case ConsoleKey.PageDown:
                VerticalOffset = Math.Min(maxTop, top + page);
                return true;

            case ConsoleKey.Home:
                HorizontalOffset = 0;
                VerticalOffset = 0;
                return true;

            default:
                return false;
        }
    }
}
