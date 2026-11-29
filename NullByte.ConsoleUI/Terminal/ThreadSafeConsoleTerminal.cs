using System.Text;
using System.Threading.Channels;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Terminal;

public sealed class ThreadSafeConsoleTerminal : IGameTerminal, IGameOutput, IAsyncDisposable
{
    private const int RefreshDelayMilliseconds = 16;
    private const ConsoleColor TerminalColor = ConsoleColor.Green;
    private const ConsoleColor NarrativeColor = ConsoleColor.Cyan;

    private readonly int maximumHistoryLines;
    private ICompletionProvider? completionProvider;
    private string prompt;

    /*
     * Multiple background threads may write to this channel.
     * Only the UI loop reads from it.
     */
    private readonly Channel<TerminalRequest> requests =
        Channel.CreateUnbounded<TerminalRequest>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

    /*
     * Only the UI loop writes commands here.
     * The game command processor reads them.
     */
    private readonly Channel<string> commands =
        Channel.CreateUnbounded<string>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

    private readonly CancellationTokenSource stopSource = new();

    // These fields are accessed only by the UI loop.
    private readonly List<HistoryLine> history = [];   // Output lines shown on screen.
    private readonly InputHistory inputHistory;    // Previously submitted commands (Up/Down).
    private readonly StringBuilder input = new();

    private bool suspended = false;

    private bool progressRunning = false;
    private string progressLabel = string.Empty;
    private Func<double> progressFunc = () => 1;
    private LivePanel? livePanel;
    private readonly List<Hotkey> globalHotkeys = [];
    private FullScreenSession? fullScreenSession;
    private FullScreenView? fullScreenView;
    private int? fullScreenHorizontalOffset;
    private int? fullScreenVerticalOffset;

    private int cursorIndex;
    private int lastWindowWidth = -1;
    private int lastWindowHeight = -1;
    private bool screenInvalidated = true;
    private bool isInputEnabled = true;
    private bool hasStarted;
    private bool hasDisposed;

    public ThreadSafeConsoleTerminal(
        string prompt = "> ",
        int maximumHistoryLines = 1_000,
        ICompletionProvider? completionProvider = null,
        int maximumInputHistory = 200)
    {
        if (string.IsNullOrEmpty(prompt))
            throw new ArgumentException("The prompt cannot be empty.", nameof(prompt));
        if (maximumHistoryLines < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumHistoryLines), "Maximum history lines must be at least one.");

        this.prompt = prompt;
        this.maximumHistoryLines = maximumHistoryLines;
        this.completionProvider = completionProvider;
        inputHistory = new InputHistory(maximumInputHistory);
    }

    public CancellationToken StoppingToken => stopSource.Token;

    public void SetCompletionProvider(ICompletionProvider provider) => completionProvider = provider;

    public void SuspendProcessing()
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(SuspendRequest.Instance);
    }

    public void ResumeProcessing()
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(ResumeRequest.Instance);
    }

    public void StartProgress(string label, Func<double> progress)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        //WriteLine(label); // This reserves the space for the progress to be displayed properly
        requests.Writer.TryWrite(new StartProgressRequest(label, progress));
    }

    public void StopProgress()
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(StopProgressRequest.Instance);
    }

    public IDisposable ShowLivePanel(LivePanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);

        if (hasDisposed || stopSource.IsCancellationRequested)
            return NoScope.Instance;

        requests.Writer.TryWrite(new ShowLivePanelRequest(panel));

        return new LivePanelScope(this, panel);
    }

    private void HideLivePanel(LivePanel panel)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(new HideLivePanelRequest(panel));
    }

    public void RegisterGlobalHotkey(Hotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);

        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(new RegisterGlobalHotkeyRequest(hotkey));
    }

    public void QueueCommand(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);

        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        commands.Writer.TryWrite(commandLine);
    }

    public FullScreenSession ShowFullScreen(FullScreenView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        FullScreenSession? session = null;
        session = new FullScreenSession(() => HideFullScreen(session!));

        if (hasDisposed || stopSource.IsCancellationRequested)
        {
            session.Complete();
            return session;
        }

        requests.Writer.TryWrite(new ShowFullScreenRequest(view, session));
        return session;
    }

    private void HideFullScreen(FullScreenSession session)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
        {
            session.Complete();
            return;
        }

        requests.Writer.TryWrite(new HideFullScreenRequest(session));
    }

    public void SetInputEnabled(bool enabled)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(new SetInputEnabledRequest(enabled));
    }

    public void SetPrompt(string prompt)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(new SetPromptRequest(prompt));
    }

    public void WriteLine() => WriteLine(string.Empty);

    public void WriteLine(string message)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        /*
         * Split embedded newlines into distinct logical history entries.
         * Normalize Windows and old Mac line endings first.
         */
        var lines = (message ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

        foreach (var line in lines)
        {
            requests.Writer.TryWrite(
                new AppendLineRequest(line, TerminalColor));
        }
    }

    /// <summary>Writes narrative output using the terminal's narrative color.</summary>
    public void WriteNarrativeLine(string message)
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        var lines = (message ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

        foreach (var line in lines)
            requests.Writer.TryWrite(new AppendLineRequest(line, NarrativeColor));
    }

    public void Clear()
    {
        if (hasDisposed || stopSource.IsCancellationRequested)
            return;

        requests.Writer.TryWrite(ClearRequest.Instance);
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (hasStarted)
            throw new InvalidOperationException("The terminal UI loop can only be started once.");

        hasStarted = true;

        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopSource.Token);

        var token = linkedSource.Token;

        try
        {
            InitializeConsole();

            while (!token.IsCancellationRequested)
            {
                var changed = ProcessPendingRequests();
                if (suspended)
                {
                    await Task.Delay(RefreshDelayMilliseconds, token);
                    continue;
                }

                changed |= ProcessKeyboardInput();

                var currentWidth = SafeWindowWidth();
                var currentHeight = SafeWindowHeight();

                if (currentWidth != lastWindowWidth ||
                    currentHeight != lastWindowHeight)
                {
                    lastWindowWidth = currentWidth;
                    lastWindowHeight = currentHeight;
                    changed = true;
                }

                if (changed || screenInvalidated || progressRunning || livePanel is not null)
                {
                    Render();
                    screenInvalidated = false;
                }

                await Task.Delay(RefreshDelayMilliseconds, token);
            }
        }
        catch (OperationCanceledException)
            when (token.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            fullScreenSession?.Complete();
            fullScreenSession = null;
            fullScreenView = null;
            commands.Writer.TryComplete();
            RestoreConsole();
        }
    }

    public IAsyncEnumerable<string> ReadCommandsAsync(CancellationToken cancellationToken = default)
        => commands.Reader.ReadAllAsync(cancellationToken);

    public void RequestStop()
    {
        if (!stopSource.IsCancellationRequested)
            stopSource.Cancel();
    }

    private void InitializeConsole()
    {
        try
        {
            Console.CursorVisible = false;
            Console.ForegroundColor = TerminalColor;
            Console.Clear();
        }
        catch
        {
            /*
             * Some hosts do not support cursor manipulation.
             * Rendering will make another attempt and provide a clearer
             * exception if the host is fundamentally incompatible.
             */
        }

        screenInvalidated = true;
    }

    private void RestoreConsole()
    {
        try
        {
            var finalRow = Math.Max(0, SafeWindowHeight() - 1);

            Console.SetCursorPosition(0, finalRow);
            Console.ForegroundColor = TerminalColor;
            Console.WriteLine();
            Console.CursorVisible = true;
        }
        catch
        {
            // The console may already be closing.
        }
    }

    private bool ProcessPendingRequests()
    {
        var changed = false;

        while (requests.Reader.TryRead(out var request))
        {
            switch (request)
            {
                case SetPromptRequest setPrompt:
                    prompt = setPrompt.Prompt;
                    changed = true;
                    break;

                case AppendLineRequest append:
                    history.Add(new HistoryLine(append.Message, append.Color));
                    TrimHistory();
                    changed = true;
                    break;

                case ClearRequest:
                    history.Clear();
                    changed = true;
                    break;

                case SetInputEnabledRequest setInputEnabled:
                    isInputEnabled = setInputEnabled.Enabled;

                    if (!isInputEnabled)
                    {
                        input.Clear();
                        cursorIndex = 0;
                        inputHistory.ResetNavigation();
                    }

                    changed = true;
                    break;

                case StartProgressRequest startProgress:
                    progressRunning = true;
                    progressLabel = startProgress.label;
                    progressFunc = startProgress.func;
                    changed = true;
                    break;

                case StopProgressRequest:
                    progressRunning = false;
                    changed = true;
                    break;

                case ShowLivePanelRequest show:
                    livePanel = show.Panel;
                    changed = true;
                    break;

                case RegisterGlobalHotkeyRequest register:
                    if (!globalHotkeys.Contains(register.Hotkey))
                        globalHotkeys.Add(register.Hotkey);
                    break;

                case ShowFullScreenRequest show:
                    fullScreenSession?.Complete();
                    fullScreenSession = show.Session;
                    fullScreenView = show.View;
                    fullScreenHorizontalOffset = null;
                    fullScreenVerticalOffset = null;
                    changed = true;
                    break;

                case HideFullScreenRequest hide:
                    if (ReferenceEquals(fullScreenSession, hide.Session))
                    {
                        fullScreenSession = null;
                        fullScreenView = null;
                        hide.Session.Complete();
                        changed = true;
                    }
                    break;

                case HideLivePanelRequest hide:
                    // Only the panel that is showing can be hidden: a late hide never removes a newer panel.
                    if (ReferenceEquals(livePanel, hide.Panel))
                    {
                        livePanel = null;
                        changed = true;
                    }
                    break;

                case SuspendRequest:
                    suspended = true;
                    break;

                case ResumeRequest:
                    suspended = false;
                    changed = true;
                    break;
            }
        }

        return changed;
    }

    private bool ProcessKeyboardInput()
    {
        var changed = false;

        while (Console.KeyAvailable)
        {
            var key = Console.ReadKey(intercept: true);

            if (HandleGlobalHotkey(key))
                continue;

            if (fullScreenSession is not null)
            {
                changed |= HandleFullScreenKey(key);
                continue;
            }

            // While a command owns the console, remaining keys are live-panel hotkeys.
            if (!isInputEnabled)
            {
                HandleHotkey(key);
                continue;
            }

            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    SubmitCurrentInput();
                    changed = true;
                    break;

                case ConsoleKey.Backspace:
                    if (cursorIndex > 0)
                    {
                        input.Remove(cursorIndex - 1, 1);
                        cursorIndex--;
                        inputHistory.ResetNavigation();
                        changed = true;
                    }

                    break;

                case ConsoleKey.Delete:
                    if (cursorIndex < input.Length)
                    {
                        input.Remove(cursorIndex, 1);
                        inputHistory.ResetNavigation();
                        changed = true;
                    }

                    break;

                case ConsoleKey.LeftArrow:
                    if (cursorIndex > 0)
                    {
                        cursorIndex--;
                        changed = true;
                    }

                    break;

                case ConsoleKey.RightArrow:
                    if (cursorIndex < input.Length)
                    {
                        cursorIndex++;
                        changed = true;
                    }

                    break;

                case ConsoleKey.Home:
                    if (cursorIndex != 0)
                    {
                        cursorIndex = 0;
                        changed = true;
                    }

                    break;

                case ConsoleKey.End:
                    if (cursorIndex != input.Length)
                    {
                        cursorIndex = input.Length;
                        changed = true;
                    }

                    break;

                case ConsoleKey.Escape:
                    if (input.Length > 0)
                    {
                        input.Clear();
                        cursorIndex = 0;
                        changed = true;
                    }
                    inputHistory.ResetNavigation();
                    break;

                case ConsoleKey.UpArrow:
                    changed |= RecallPreviousInput();
                    break;

                case ConsoleKey.DownArrow:
                    changed |= RecallNextInput();
                    break;

                case ConsoleKey.Tab:
                    changed |= CompleteInput();
                    break;

                default:
                    if (!char.IsControl(key.KeyChar))
                    {
                        input.Insert(cursorIndex, key.KeyChar);
                        cursorIndex++;
                        inputHistory.ResetNavigation();
                        changed = true;
                    }

                    break;
            }
        }

        return changed;
    }

    private bool HandleFullScreenKey(ConsoleKeyInfo key)
    {
        if (fullScreenView is not null)
        {
            var offsets = FullScreenRenderer.GetOffsets(
                fullScreenView,
                Math.Max(1, SafeWindowWidth() - 1),
                SafeWindowHeight(),
                fullScreenHorizontalOffset,
                fullScreenVerticalOffset);
            fullScreenHorizontalOffset = offsets.Horizontal;
            fullScreenVerticalOffset = offsets.Vertical;
        }

        switch (key.Key)
        {
            case ConsoleKey.Escape:
                var session = fullScreenSession;
                fullScreenSession = null;
                fullScreenView = null;
                session?.Complete();
                return true;

            case ConsoleKey.LeftArrow:
                fullScreenHorizontalOffset = Math.Max(0, fullScreenHorizontalOffset.GetValueOrDefault() - 1);
                return true;

            case ConsoleKey.RightArrow:
                fullScreenHorizontalOffset = Math.Min(GetFullScreenMaxHorizontalOffset(), fullScreenHorizontalOffset.GetValueOrDefault() + 1);
                return true;

            case ConsoleKey.UpArrow:
                fullScreenVerticalOffset = Math.Max(0, fullScreenVerticalOffset.GetValueOrDefault() - 1);
                return true;

            case ConsoleKey.DownArrow:
                fullScreenVerticalOffset = Math.Min(GetFullScreenMaxVerticalOffset(), fullScreenVerticalOffset.GetValueOrDefault() + 1);
                return true;

            case ConsoleKey.PageUp:
                fullScreenVerticalOffset = Math.Max(0, fullScreenVerticalOffset.GetValueOrDefault() - Math.Max(1, SafeWindowHeight() - 2));
                return true;

            case ConsoleKey.PageDown:
                fullScreenVerticalOffset = Math.Min(GetFullScreenMaxVerticalOffset(), fullScreenVerticalOffset.GetValueOrDefault() + Math.Max(1, SafeWindowHeight() - 2));
                return true;

            case ConsoleKey.Home:
                fullScreenHorizontalOffset = 0;
                fullScreenVerticalOffset = 0;
                return true;

            default:
                return false;
        }
    }

    private int GetFullScreenMaxHorizontalOffset()
    {
        if (fullScreenView is null)
            return 0;

        var contentWidth = fullScreenView.Lines.Count == 0 ? 0 : fullScreenView.Lines.Max(line => line.Length);
        return Math.Max(0, contentWidth - Math.Max(1, SafeWindowWidth() - 1));
    }

    private int GetFullScreenMaxVerticalOffset()
    {
        if (fullScreenView is null)
            return 0;

        var contentHeight = Math.Max(0, SafeWindowHeight() - 2);
        return Math.Max(0, fullScreenView.Lines.Count - contentHeight);
    }

    private bool HandleGlobalHotkey(ConsoleKeyInfo key)
    {
        foreach (var hotkey in globalHotkeys)
        {
            if (!hotkey.Matches(key))
                continue;

            try
            {
                hotkey.Pressed();
            }
            catch (Exception exception)
            {
                history.Add(new HistoryLine($"Hotkey failed: {exception.Message}", TerminalColor));
                TrimHistory();
            }

            return true;
        }

        return false;
    }

    private void HandleHotkey(ConsoleKeyInfo key)
    {
        if (livePanel is null)
            return;

        foreach (var hotkey in livePanel.Hotkeys)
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
                history.Add(new HistoryLine($"Hotkey failed: {exception.Message}", TerminalColor));
                TrimHistory();
            }

            return;
        }
    }

    private void SubmitCurrentInput()
    {
        var command = input.ToString();

        if (!string.IsNullOrWhiteSpace(command))
        {
            // Echo the submitted command into the output history.
            history.Add(new HistoryLine($"{prompt}{command}", TerminalColor));
            TrimHistory();

            commands.Writer.TryWrite(command);
        }

        inputHistory.Add(command);

        input.Clear();
        cursorIndex = 0;
    }

    private bool RecallPreviousInput()
    {
        var entry = inputHistory.Previous(input.ToString());
        return entry is not null && ReplaceInput(entry);
    }

    private bool RecallNextInput()
    {
        var entry = inputHistory.Next();
        return entry is not null && ReplaceInput(entry);
    }

    private bool ReplaceInput(string text)
    {
        input.Clear();
        input.Append(text);
        cursorIndex = input.Length;

        return true;
    }

    private bool CompleteInput()
    {
        if (completionProvider is null)
            return false;

        var current = input.ToString();
        var result = completionProvider.Complete(current, cursorIndex);

        if (!result.HasCandidates)
            return false;

        var replaced = current.Substring(result.ReplaceStart, result.ReplaceLength);
        var extended = !string.Equals(replaced, result.Replacement, StringComparison.Ordinal);

        if (extended)
        {
            input.Remove(result.ReplaceStart, result.ReplaceLength);
            input.Insert(result.ReplaceStart, result.Replacement);
            cursorIndex = result.ReplaceStart + result.Replacement.Length;
            inputHistory.ResetNavigation();
        }

        // Still ambiguous and nothing more could be typed for the user:
        // show the options, like a shell does on a second Tab.
        if (!extended && result.Candidates.Count > 1)
        {
            history.Add(new HistoryLine($"{prompt}{current}", TerminalColor));
            history.Add(new HistoryLine(string.Join("  ", result.Candidates), TerminalColor));
            TrimHistory();
            extended = true;
        }

        return extended;
    }

    private void TrimHistory()
    {
        var extraLines = history.Count - maximumHistoryLines;

        if (extraLines > 0)
            history.RemoveRange(0, extraLines);
    }

    private void Render()
    {
        var width = SafeWindowWidth();
        var height = SafeWindowHeight();

        if (fullScreenView is not null)
        {
            RenderFullScreen(width, height);
            return;
        }

        /*
         * Avoid writing into the console's final physical column.
         * In some terminal hosts that causes an automatic line wrap
         * and can scroll the whole display.
         */
        var usableWidth = Math.Max(1, width - 1);

        // The final row is reserved for input.
        var outputHeight = Math.Max(0, height - 1);

        // While progress or a live panel is showing, the last output rows belong to it.
        var panelRows = livePanel is not null ? Math.Min(2, outputHeight) : 0;
        var historyHeight = Math.Max(0, outputHeight - (panelRows > 0 ? panelRows : progressRunning ? 1 : 0));

        Console.CursorVisible = false;

        var wrappedOutput = BuildVisibleOutput(usableWidth, historyHeight);
        wrappedOutput.Reverse();

        for (var row = 0; row < historyHeight; row++)
        {
            var rendered = row < wrappedOutput.Count ? wrappedOutput[row] : new RenderedLine(string.Empty, TerminalColor);
            WriteRow(historyHeight - row - 1, rendered.Text, usableWidth, rendered.Color);
        }

        if (panelRows > 0)
            WritePanelRows(outputHeight - panelRows, panelRows, usableWidth);
        else if (progressRunning && outputHeight > 0)
            WriteProgressRow(outputHeight - 1, usableWidth);

        RenderInputLine(row: height - 1, usableWidth);

        if (!progressRunning && livePanel is null)
            Console.CursorVisible = true;
    }

    private void RenderFullScreen(int width, int height)
    {
        var usableWidth = Math.Max(1, width - 1);
        var rows = FullScreenRenderer.Render(
            fullScreenView!,
            usableWidth,
            height,
            fullScreenHorizontalOffset,
            fullScreenVerticalOffset);

        Console.CursorVisible = false;
        for (var row = 0; row < rows.Count; row++)
            WriteRow(row, rows[row], usableWidth);
    }

    private List<RenderedLine> BuildVisibleOutput(int usableWidth, int outputHeight)
    {
        if (outputHeight == 0)
            return [];

        var wrapped = new List<RenderedLine>();

        foreach (var historyLine in history)
        {
            WrapLine(historyLine, usableWidth, wrapped);
        }

        if (wrapped.Count <= outputHeight)
            return wrapped;

        return wrapped.GetRange(
            wrapped.Count - outputHeight,
            outputHeight);
    }

    private static void WrapLine(HistoryLine line, int width, List<RenderedLine> destination)
    {
        if (line.Text.Length == 0)
        {
            destination.Add(new RenderedLine(string.Empty, line.Color));
            return;
        }

        var index = 0;

        while (index < line.Text.Length)
        {
            var length = Math.Min(width, line.Text.Length - index);
            destination.Add(new RenderedLine(line.Text.Substring(index, length), line.Color));
            index += length;
        }
    }

    private void RenderInputLine(int row, int usableWidth)
    {
        if (row < 0)
            return;

        var completeInput = prompt + input;
        var absoluteCursorPosition = prompt.Length + cursorIndex;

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

        var foregroundColor = Console.ForegroundColor;
        var inputColor = isInputEnabled ? TerminalColor : ConsoleColor.DarkGray;
        WriteRow(row, visibleInput, usableWidth, inputColor);
        Console.ForegroundColor = foregroundColor;

        var visibleCursorPosition = absoluteCursorPosition - horizontalOffset;
        visibleCursorPosition = Math.Clamp(visibleCursorPosition, 0, usableWidth - 1);

        Console.SetCursorPosition(visibleCursorPosition, row);
    }

    private static void WriteRow(int row, string text, int usableWidth, ConsoleColor color = TerminalColor)
    {
        if (text.Length > usableWidth)
            text = text[..usableWidth];

        Console.SetCursorPosition(0, row);
        var previousColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.Write(text);

        var remaining = usableWidth - text.Length;

        if (remaining > 0)
            Console.Write(new string(' ', remaining));

        Console.ForegroundColor = previousColor;
    }

    private void WriteProgressRow(int row, int usableWidth)
        => WriteRow(row, FormatProgress(progressLabel, progressFunc()), usableWidth);

    private void WritePanelRows(int firstRow, int rows, int usableWidth)
    {
        var panel = livePanel!;

        var progress = SafeCall(panel.Progress, null);
        WriteRow(firstRow, PanelFormatter.FormatBar(panel.Title, progress, Environment.TickCount64 / 80), usableWidth);

        if (rows > 1)
        {
            var detail = SafeCall(panel.Detail, string.Empty);
            WriteRow(firstRow + 1, PanelFormatter.FormatDetail(detail, panel.Hotkeys, usableWidth), usableWidth);
        }
    }

    // The panel's functions belong to the caller: a bug in one must not take down the UI loop.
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

    private static string FormatProgress(string label, double progress)
    {
        const int width = 24;

        var filled = (int)Math.Round(progress * width);

        var bar =
            new string('=', filled) +
            new string(' ', width - filled);

        return $"{label}... [{bar}] {progress:P0}";
    }

    private static int SafeWindowWidth()
    {
        try
        {
            return Math.Max(2, Console.WindowWidth);
        }
        catch
        {
            return 80;
        }
    }

    private static int SafeWindowHeight()
    {
        try
        {
            return Math.Max(2, Console.WindowHeight);
        }
        catch
        {
            return 25;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (hasDisposed)
            return;

        hasDisposed = true;

        RequestStop();

        requests.Writer.TryComplete();
        commands.Writer.TryComplete();

        stopSource.Dispose();

        await ValueTask.CompletedTask;
    }

    private abstract record TerminalRequest;

    private sealed record AppendLineRequest(string Message, ConsoleColor Color) : TerminalRequest;

    private sealed record HistoryLine(string Text, ConsoleColor Color);

    private sealed record RenderedLine(string Text, ConsoleColor Color);

    private sealed record ClearRequest : TerminalRequest
    {
        public static ClearRequest Instance { get; } = new();
    }

    private sealed record SetPromptRequest(string Prompt) : TerminalRequest;

    private sealed record SetInputEnabledRequest(bool Enabled) : TerminalRequest;

    private sealed record StartProgressRequest(string label, Func<double> func) : TerminalRequest;
    private sealed record StopProgressRequest() : TerminalRequest
    {
        public static StopProgressRequest Instance { get; } = new();
    }

    private sealed record ShowLivePanelRequest(LivePanel Panel) : TerminalRequest;

    private sealed record ShowFullScreenRequest(FullScreenView View, FullScreenSession Session) : TerminalRequest;

    private sealed record RegisterGlobalHotkeyRequest(Hotkey Hotkey) : TerminalRequest;

    private sealed record HideFullScreenRequest(FullScreenSession Session) : TerminalRequest;

    private sealed record HideLivePanelRequest(LivePanel Panel) : TerminalRequest;

    private sealed class LivePanelScope(ThreadSafeConsoleTerminal terminal, LivePanel panel) : IDisposable
    {
        private int disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
                terminal.HideLivePanel(panel);
        }
    }

    private sealed class NoScope : IDisposable
    {
        public static NoScope Instance { get; } = new();

        public void Dispose() { }
    }

    private sealed record SuspendRequest() : TerminalRequest
    {
        public static SuspendRequest Instance { get; } = new();
    }

    private sealed record ResumeRequest() : TerminalRequest
    {
        public static ResumeRequest Instance { get; } = new();
    }
}