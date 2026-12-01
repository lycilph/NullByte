namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The full-screen view that is showing (if any), its viewport and its optional selection.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only.
/// </remarks>
internal sealed class FullScreenController
{
    private FullScreenSession? session;
    private FullScreenView? view;
    private bool selectionPending;

    public bool IsActive => view is not null;
    public FullScreenView? View => view;
    public int? SelectedOptionIndex { get; private set; }

    public int? HighlightedLine
        => view?.SelectableLines is { Count: > 0 } lines
            ? lines[SelectedOptionIndex ?? 0]
            : null;

    public int? HorizontalOffset { get; private set; }
    public int? VerticalOffset { get; private set; }

    public void Show(FullScreenView newView, FullScreenSession newSession)
    {
        session?.Complete();
        session = newSession;
        view = newView;
        SelectedOptionIndex = newView.SelectableLines is { Count: > 0 } ? 0 : null;
        selectionPending = false;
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

    public void Close() => Close(null);

    private void Close(int? selectedOptionIndex)
    {
        var closing = session;
        session = null;
        view = null;
        SelectedOptionIndex = null;
        selectionPending = false;
        closing?.Complete(selectedOptionIndex);
    }

    public bool HandleKey(ConsoleKeyInfo key, int usableWidth, int height)
    {
        if (view is null)
            return false;

        if (selectionPending)
            return true;

        var offsets = FullScreenRenderer.GetOffsets(view, usableWidth, height, HorizontalOffset, VerticalOffset);
        var left = offsets.Horizontal;
        var top = offsets.Vertical;
        HorizontalOffset = left;
        VerticalOffset = top;

        var displayLines = FullScreenRenderer.GetDisplayLines(view, usableWidth);
        var maxLeft = Math.Max(0, (displayLines.Count == 0 ? 0 : displayLines.Max(line => line.Length)) - usableWidth);
        var maxTop = Math.Max(0, displayLines.Count - Math.Max(0, height - 2));
        var page = Math.Max(1, height - 2);
        var selectableCount = view.SelectableLines?.Count ?? 0;

        if (selectableCount > 0)
        {
            switch (key.Key)
            {
                case ConsoleKey.Escape:
                    Close();
                    return true;
                case ConsoleKey.Enter:
                    selectionPending = true;
                    session?.CompleteSelection(SelectedOptionIndex ?? 0);
                    return true;
                case ConsoleKey.UpArrow:
                    SelectOption(((SelectedOptionIndex ?? 0) - 1 + selectableCount) % selectableCount, usableWidth, height);
                    return true;
                case ConsoleKey.DownArrow:
                    SelectOption(((SelectedOptionIndex ?? 0) + 1) % selectableCount, usableWidth, height);
                    return true;
            }

            var number = NumberKeyIndex(key.Key);
            if (number >= 0)
            {
                if (number < selectableCount)
                    SelectOption(number, usableWidth, height);

                return true;
            }
        }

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

    public bool Update(FullScreenSession target, FullScreenView newView)
    {
        if (!ReferenceEquals(session, target))
            return false;

        view = newView;
        SelectedOptionIndex = newView.SelectableLines is { Count: > 0 } ? 0 : null;
        selectionPending = false;
        HorizontalOffset = null;
        VerticalOffset = null;
        target.PrepareForNextSelection();
        return true;
    }

    private void SelectOption(int index, int width, int height)
    {
        SelectedOptionIndex = index;
        var sourceLine = view!.SelectableLines![index];
        var line = FullScreenRenderer.GetDisplayLineIndex(view, width, sourceLine);
        var (_, top) = FullScreenRenderer.GetOffsets(view, width, height, HorizontalOffset, VerticalOffset);
        var contentHeight = Math.Max(0, height - 2);

        if (line < top)
            VerticalOffset = line;
        else if (line >= top + contentHeight)
            VerticalOffset = Math.Max(0, line - contentHeight + 1);
    }

    private static int NumberKeyIndex(ConsoleKey key) => key switch
    {
        ConsoleKey.D1 or ConsoleKey.NumPad1 => 0,
        ConsoleKey.D2 or ConsoleKey.NumPad2 => 1,
        ConsoleKey.D3 or ConsoleKey.NumPad3 => 2,
        ConsoleKey.D4 or ConsoleKey.NumPad4 => 3,
        ConsoleKey.D5 or ConsoleKey.NumPad5 => 4,
        ConsoleKey.D6 or ConsoleKey.NumPad6 => 5,
        ConsoleKey.D7 or ConsoleKey.NumPad7 => 6,
        ConsoleKey.D8 or ConsoleKey.NumPad8 => 7,
        ConsoleKey.D9 or ConsoleKey.NumPad9 => 8,
        ConsoleKey.D0 or ConsoleKey.NumPad0 => 9,
        _ => -1
    };
}
