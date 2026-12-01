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
    private readonly MatrixRain matrixRain = new(framesPerStep: 1);

    public void Render(TerminalState state)
    {
        var width = console.Width;
        var height = console.Height;

        if (state.ActiveTextEditor is { } textEditor)
        {
            RenderTextEditor(textEditor, width, height);
            return;
        }

        if (state.FullScreen.GetView(Math.Max(1, width - 1), height) is { } view)
        {
            RenderFullScreen(state.FullScreen, view, width, height);
            return;
        }

        var usableWidth = Math.Max(1, width - 1);
        var outputHeight = Math.Max(0, height - 1);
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
        var usableWidth = Math.Max(1, width - 1);
        var rows = FullScreenRenderer.Render(view, usableWidth, height, fullScreen.HorizontalOffset, fullScreen.VerticalOffset);
        var background = view.HasMatrixRainBackground ? matrixRain.RenderFrame(usableWidth, height) : null;

        console.SetCursorVisible(false);
        var top = FullScreenRenderer.GetOffsets(view, usableWidth, height, fullScreen.HorizontalOffset, fullScreen.VerticalOffset).Vertical;

        if (background is not null)
        {
            var invertedRows = new HashSet<int>();
            for (var row = 1; row < rows.Count - 1; row++)
            {
                var contentIndex = top + row - 1;
                if (view.InvertedRows?.Contains(contentIndex) == true)
                    invertedRows.Add(row);
            }

            console.WriteFrame(rows, usableWidth, view.Color, background, invertedRows);
            return;
        }

        for (var row = 0; row < rows.Count; row++)
        {
            var contentIndex = top + row - 1;
            var inverted = row > 0 && row < rows.Count - 1 && view.InvertedRows?.Contains(contentIndex) == true;
            console.WriteRow(row, rows[row], usableWidth, view.Color, inverted);
        }
    }

    private void RenderTextEditor(TextEditor editor, int width, int height)
    {
        var usableWidth = Math.Max(1, width - 1);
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
            string.IsNullOrEmpty(editor.Status) ? $"Line {buffer.CursorY + 1}/{buffer.Lines.Count}, Col {buffer.CursorX + 1}" : editor.Status,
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
        var horizontalOffset = absoluteCursorPosition >= usableWidth ? absoluteCursorPosition - usableWidth + 1 : 0;
        var visibleInput = completeInput.Length > horizontalOffset ? completeInput[horizontalOffset..] : string.Empty;
        if (visibleInput.Length > usableWidth)
            visibleInput = visibleInput[..usableWidth];

        var color = editor.IsEnabled ? TerminalColors.Output : TerminalColors.DisabledInput;
        console.WriteRow(row, visibleInput, usableWidth, color);
        var visibleCursorPosition = Math.Clamp(absoluteCursorPosition - horizontalOffset, 0, usableWidth - 1);
        console.SetCursorPosition(visibleCursorPosition, row);
    }

    private void WriteProgressRow(ProgressIndicator progress, int row, int usableWidth)
        => console.WriteRow(row, PanelFormatter.FormatBar(progress.Label, SafeCall(progress.Source, 0.0), 0), usableWidth, TerminalColors.Output);

    private void WritePanelRows(LivePanel panel, int firstRow, int rows, int usableWidth)
    {
        var progress = SafeCall(panel.Progress, null);
        console.WriteRow(firstRow, PanelFormatter.FormatBar(panel.Title, progress, Environment.TickCount64 / 80), usableWidth, TerminalColors.Output);

        if (rows > 1)
        {
            var detail = SafeCall(panel.Detail, string.Empty);
            console.WriteRow(firstRow + 1, PanelFormatter.FormatDetail(detail, panel.Hotkeys, usableWidth), usableWidth, TerminalColors.Output);
        }
    }

    private static T SafeCall<T>(Func<T> function, T fallback)
    {
        try { return function(); }
        catch { return fallback; }
    }
}
