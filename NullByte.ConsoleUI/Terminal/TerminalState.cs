using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Everything the terminal UI loop owns and changes: the output, the input line, the progress bar,
/// the live panel, the hotkeys and the full-screen view. It has no console and no threads, so it can
/// be driven directly with requests and keys.
/// </summary>
/// <remarks>
/// Not thread-safe. Other threads change it only by posting <see cref="TerminalRequest"/>s.
/// </remarks>
internal sealed class TerminalState
{
    private const ConsoleModifiers SignificantHotkeyModifiers = ConsoleModifiers.Control | ConsoleModifiers.Alt;
    private readonly List<Hotkey> globalHotkeys = [];

    public TerminalState(
        string prompt,
        int maximumHistoryLines,
        int maximumInputHistory,
        ICompletionProvider? completionProvider,
        Action<string> submitCommand)
    {
        History = new OutputHistory(maximumHistoryLines);
        Editor = new LineEditor(
            prompt,
            new InputHistory(maximumInputHistory),
            submitCommand,
            text => History.Add(text, TerminalColors.Output))
        {
            CompletionProvider = completionProvider
        };
    }

    public OutputHistory History { get; }

    public LineEditor Editor { get; }

    public FullScreenController FullScreen { get; } = new();

    public ProgressIndicator Progress { get; } = new();

    public LivePanel? LivePanel { get; set; }

    /// <summary>Gets or sets the text editor that owns the keyboard and the screen, or null.</summary>
    public TextEditor? ActiveTextEditor { get; set; }

    /// <summary>Gets whether the screen has to be redrawn every frame (an animated bar or a live panel).</summary>
    public bool NeedsContinuousRedraw => Progress.IsRunning || LivePanel is not null;

    public void RegisterGlobalHotkey(Hotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);

        // A terminal can outlive a game session. Replace the previous callback for this
        // gesture so it cannot keep dispatching through a command registry from an old session.
        globalHotkeys.RemoveAll(existing =>
            existing.Key == hotkey.Key &&
            (existing.Modifiers & SignificantHotkeyModifiers) ==
            (hotkey.Modifiers & SignificantHotkeyModifiers));

        globalHotkeys.Add(hotkey);
    }

    /// <summary>
    /// Routes a key: an open text editor takes everything (not even global hotkeys apply), then global
    /// hotkeys, then the full-screen view, then (while a command owns the console) the hotkeys of the
    /// live panel, otherwise the input line.
    /// Returns whether the screen has to be redrawn.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key, int usableWidth, int height)
    {
        if (ActiveTextEditor is { } textEditor)
        {
            var changed = textEditor.HandleKey(key);

            // Leaving the editor changes the whole screen.
            if (!textEditor.IsFinished)
                return changed;

            ActiveTextEditor = null;
            return true;
        }

        if (TryInvokeHotkey(globalHotkeys, key, out var failed))
            return failed;

        if (FullScreen.IsActive)
            return FullScreen.HandleKey(key, usableWidth, height);

        if (!Editor.IsEnabled)
        {
            // While a command owns the console, remaining keys are live-panel hotkeys.
            var panelHotkeyFailed = false;

            if (LivePanel is { } panel)
                TryInvokeHotkey(panel.Hotkeys, key, out panelHotkeyFailed);

            return panelHotkeyFailed;
        }

        return Editor.HandleKey(key);
    }

    private bool TryInvokeHotkey(IReadOnlyList<Hotkey> hotkeys, ConsoleKeyInfo key, out bool failed)
    {
        failed = false;

        foreach (var hotkey in hotkeys)
        {
            if (!hotkey.Matches(key))
                continue;

            try
            {
                hotkey.Pressed();
            }
            catch (Exception exception)
            {
                // A failing hotkey must not take down the UI loop.
                History.Add($"Hotkey failed: {exception.Message}", TerminalColors.Output);
                failed = true;
            }

            return true;
        }

        return false;
    }
}
