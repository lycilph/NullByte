namespace NullByte.ConsoleUI.Terminal;

/// <summary>The full-screen view that is showing (if any) and how far it has been panned.</summary>
/// <remarks>Not thread-safe. Owned and used by the terminal UI loop only.</remarks>
internal sealed class FullScreenController
{
    private FullScreenSession? session;
    private FullScreenView? view;

    public bool IsActive => view is not null;
    public FullScreenView? View => view;
    public int? HorizontalOffset { get; private set; }
    public int? VerticalOffset { get; private set; }

    public FullScreenView? GetView(int width, int height)
    {
        if (view?.LayoutFactory is not { } factory)
            return view;

        view = factory(width, height);
        return view;
    }

    public void Show(FullScreenView newView, FullScreenSession newSession)
    {
        session?.Complete();
        view?.OnClose?.Invoke();
        session = newSession;
        view = newView;
        HorizontalOffset = null;
        VerticalOffset = null;
    }

    public bool Hide(FullScreenSession target)
    {
        if (!ReferenceEquals(session, target))
            return false;
        Close();
        return true;
    }

    public void Close()
    {
        var closing = session;
        var closingView = view;
        session = null;
        view = null;
        HorizontalOffset = null;
        VerticalOffset = null;
        closing?.Complete();
        closingView?.OnClose?.Invoke();
    }

    public bool HandleKey(ConsoleKeyInfo key, int usableWidth, int height)
    {
        if (view is null)
            return false;

        if (view.KeyHandler is { } handler)
        {
            var updated = handler(key, usableWidth, height);
            if (updated is null)
                Close();
            else
                view = updated;

            HorizontalOffset = null;
            VerticalOffset = null;
            return true;
        }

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
            case ConsoleKey.Escape: Close(); return true;
            case ConsoleKey.LeftArrow: HorizontalOffset = Math.Max(0, left - 1); return true;
            case ConsoleKey.RightArrow: HorizontalOffset = Math.Min(maxLeft, left + 1); return true;
            case ConsoleKey.UpArrow: VerticalOffset = Math.Max(0, top - 1); return true;
            case ConsoleKey.DownArrow: VerticalOffset = Math.Min(maxTop, top + 1); return true;
            case ConsoleKey.PageUp: VerticalOffset = Math.Max(0, top - page); return true;
            case ConsoleKey.PageDown: VerticalOffset = Math.Min(maxTop, top + page); return true;
            case ConsoleKey.Home: HorizontalOffset = 0; VerticalOffset = 0; return true;
            default: return false;
        }
    }
}
