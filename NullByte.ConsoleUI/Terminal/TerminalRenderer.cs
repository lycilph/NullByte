namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Draws a <see cref="TerminalState"/> onto the console: the output history, the progress bar or live
/// panel, the input line, or the full-screen view.
/// </summary>
/// <remarks>
/// Reads the state. The one thing it updates is the text editor's scroll position, which depends on the
/// window size. Not thread-safe; used by the terminal UI loop only.
/// </remarks>
internal sealed class TerminalRenderer(ITerminalConsole console)
{
    private FullScreenView? lastFullScreenView;

    public void Render(TerminalState state)
    {
        var width = console.Width;
        var height = console.Height;

        if (state.ActiveTextEditor is { } textEditor)
        {
            lastFullScreenView = null;
            RenderTextEditor(textEditor, width, height);
            return;
        }

        if (state.FullScreen.View is { } view)
        {
            RenderFullScreen(state.FullScreen, view, width, height);
            return;
        }

        lastFullScreenView = null;

        /*
         * Avoid writing into the console's final physical column.
         * In some terminal hosts that causes an automatic line wrap
         * and can scroll the whole display.
         */
        var usableWidth = Math.Max(1, width - 1);

        // The final row is reserved for input.
        var outputHeight = Math.Max(0, height - 1);

        // While progress or a live panel is showing, the last output rows belong to it.
        var panelRows = state.LivePanel is not null ? Math.Min(2, outputHeight) : 0;
        var historyHeight = Math.Max(0, outputHeight - (panelRows > 0 ? panelRows : state.Progress.IsRunning ? 1 : 0));

        console.SetCursorVisible(false);

        var rows = state.History.BuildVisibleRows(usableWidth, historyHeight);

        for (var row = 0; row < historyHeight; row++)
        {
            var line = row < rows.Count ? rows[row] : null;
            console.WriteRow(
                historyHeight - row - 1,
                line?.Text ?? string.Empty,
                usableWidth,
                line?.Color ?? TerminalColors.Output);
        }

        if (panelRows > 0)
            WritePanelRows(state.LivePanel!, outputHeight - panelRows, panelRows, usableWidth);
        else if (state.Progress.IsRunning && outputHeight > 0)
            WriteProgressRow(state.Progress, outputHeight - 1, usableWidth);

        WriteInputLine(state.Editor, height - 1, usableWidth);

        if (!state.NeedsContinuousRedraw)
            console.SetCursorVisible(true);
    }

    private void RenderFullScreen(FullScreenController fullScreen, FullScreenView view, int width, int height)
    {
        // A new view replaces the previous content. Clear the viewport before drawing it so
        // terminal hosts cannot retain cells from the old highlighted row.
        if (!ReferenceEquals(lastFullScreenView, view))
        {
            console.ClearScreen();
            lastFullScreenView = view;
        }

        var usableWidth = Math.Max(1, width - 1);
        var rows = FullScreenRenderer.Render(
            view,
            usableWidth,
            height,
            fullScreen.HorizontalOffset,
            fullScreen.VerticalOffset);
        var (_, top) = FullScreenRenderer.GetOffsets(
            view,
            usableWidth,
            height,
            fullScreen.HorizontalOffset,
            fullScreen.VerticalOffset);

        var highlightedLine = fullScreen.HighlightedLine is { } sourceLine
            ? FullScreenRenderer.GetDisplayLineIndex(view, usableWidth, sourceLine)
            : (int?)null;
        var highlightedRow = highlightedLine is { } line
            && line >= top
            && line < top + Math.Max(0, height - 2)
                ? line - top + 1
                : -1;

        console.SetCursorVisible(false);

        for (var row = 0; row < rows.Count; row++)
            console.WriteRow(row, rows[row], usableWidth, TerminalColors.Output, inverted: row == highlightedRow);
    }

    private void RenderTextEditor(TextEditor editor, int width, int height)
    {
        var usableWidth = Math.Max(1, width - 1);

        // A header row, the text, a status row and two rows of shortcuts.
        var editHeight = Math.Max(1, height - 4);
        var buffer = editor.Buffer;
        buffer.Fit(usableWidth, editHeight);

        console.SetCursorVisible(false);

        var modifiedTag = buffer.IsDirty ? "Modified" : "        ";
        var title = $"  NullByte nano 7.2 (BitOS)     File: {editor.Filename}";
        var titleRoom = Math.Max(0, usableWidth - modifiedTag.Length);
        title = title.Length > titleRoom ? title[..titleRoom] : title.PadRight(titleRoom);

        var rows = new List<(string Text, bool Inverted)> { (title + modifiedTag, true) };

        for (var row = 0; row < editHeight; row++)
        {
            var lineIndex = buffer.ScrollY + row;
            var visible = string.Empty;

            if (lineIndex < buffer.Lines.Count && buffer.ScrollX < buffer.Lines[lineIndex].Length)
            {
                var line = buffer.Lines[lineIndex];
                visible = line.Substring(buffer.ScrollX, Math.Min(usableWidth, line.Length - buffer.ScrollX));
            }

            rows.Add((visible, false));
        }

        rows.Add((
            string.IsNullOrEmpty(editor.Status)
                ? $"Line {buffer.CursorY + 1}/{buffer.Lines.Count}, Col {buffer.CursorX + 1}"
                : editor.Status,
            true));
        rows.Add((Shortcut("^O", "Write Out") + Shortcut("^C", "Clear") + Shortcut("^X", "Exit"), false));
        rows.Add((Shortcut("Tab", "Indent (2sp)") + Shortcut("Arrows", "Move Cursor"), false));

        for (var row = 0; row < rows.Count && row < height; row++)
            console.WriteRow(row, rows[row].Text, usableWidth, TerminalColors.Output, rows[row].Inverted);

        var cursorColumn = Math.Clamp(buffer.CursorX - buffer.ScrollX, 0, usableWidth - 1);
        var cursorRow = Math.Clamp(buffer.CursorY - buffer.ScrollY + 1, 1, Math.Min(editHeight, height - 1));
        console.SetCursorPosition(cursorColumn, cursorRow);
        console.SetCursorVisible(true);
    }

    private static string Shortcut(string key, string label) => $"{key} {label,-14}";

    private void WriteInputLine(LineEditor editor, int row, int usableWidth)
    {
        if (row < 0)
            return;

        var completeInput = editor.Prompt + editor.Text;
        var absoluteCursorPosition = editor.Prompt.Length + editor.CursorIndex;

        /*
         * Horizontally scroll the input when it exceeds the width.
         * Keep the cursor visible near the right side.
         */
        var horizontalOffset = 0;

        if (absoluteCursorPosition >= usableWidth)
            horizontalOffset = absoluteCursorPosition - usableWidth + 1;

        var visibleInput = completeInput.Length > horizontalOffset
            ? completeInput[horizontalOffset..]
            : string.Empty;

        if (visibleInput.Length > usableWidth)
            visibleInput = visibleInput[..usableWidth];

        var color = editor.IsEnabled ? TerminalColors.Output : TerminalColors.DisabledInput;
        console.WriteRow(row, visibleInput, usableWidth, color);

        var visibleCursorPosition = Math.Clamp(absoluteCursorPosition - horizontalOffset, 0, usableWidth - 1);
        console.SetCursorPosition(visibleCursorPosition, row);
    }

    private void WriteProgressRow(ProgressIndicator progress, int row, int usableWidth)
        => console.WriteRow(
            row,
            PanelFormatter.FormatBar(progress.Label, SafeCall(progress.Source, 0.0), 0),
            usableWidth,
            TerminalColors.Output);

    private void WritePanelRows(LivePanel panel, int firstRow, int rows, int usableWidth)
    {
        var progress = SafeCall(panel.Progress, null);
        console.WriteRow(
            firstRow,
            PanelFormatter.FormatBar(panel.Title, progress, Environment.TickCount64 / 80),
            usableWidth,
            TerminalColors.Output);

        if (rows > 1)
        {
            var detail = SafeCall(panel.Detail, string.Empty);
            console.WriteRow(
                firstRow + 1,
                PanelFormatter.FormatDetail(detail, panel.Hotkeys, usableWidth),
                usableWidth,
                TerminalColors.Output);
        }
    }

    // The functions belong to the caller: a bug in one must not take down the UI loop.
    private static T SafeCall<T>(Func<T> function, T fallback)
    {
        try
        {
            return function();
        }
        catch
        {
            return fallback;
        }
    }
}
