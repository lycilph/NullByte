using System.Threading.Channels;
using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The game's console terminal. Any thread may write output and post changes; a single UI loop
/// (<see cref="RunAsync"/>) reads the keyboard, applies the changes and draws.
/// </summary>
/// <remarks>
/// This class is only the thread-safe front: it turns calls into <see cref="TerminalRequest"/>s and
/// runs the loop. The state lives in <see cref="TerminalState"/> (with <see cref="OutputHistory"/>,
/// <see cref="LineEditor"/>, <see cref="FullScreenController"/> and <see cref="TextEditor"/>), drawing in
/// <see cref="TerminalRenderer"/> and the real console behind <see cref="ITerminalConsole"/>.
/// </remarks>
public sealed class ThreadSafeConsoleTerminal : IGameTerminal, IGameOutput, IAsyncDisposable
{
    private const int RefreshDelayMilliseconds = 16;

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

    // These are used only by the UI loop.
    private readonly ITerminalConsole console;
    private readonly TerminalState state;
    private readonly TerminalRenderer renderer;
    private int lastWindowWidth = -1;
    private int lastWindowHeight = -1;
    private bool screenInvalidated = true;

    private int started;
    private volatile bool hasDisposed;

    public ThreadSafeConsoleTerminal(
        string prompt = "> ",
        int maximumHistoryLines = 1_000,
        ICompletionProvider? completionProvider = null,
        int maximumInputHistory = 200)
        : this(new SystemConsole(), prompt, maximumHistoryLines, completionProvider, maximumInputHistory)
    {
    }

    internal ThreadSafeConsoleTerminal(
        ITerminalConsole console,
        string prompt = "> ",
        int maximumHistoryLines = 1_000,
        ICompletionProvider? completionProvider = null,
        int maximumInputHistory = 200)
    {
        ArgumentNullException.ThrowIfNull(console);

        if (string.IsNullOrEmpty(prompt))
            throw new ArgumentException("The prompt cannot be empty.", nameof(prompt));
        if (maximumHistoryLines < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumHistoryLines), "Maximum history lines must be at least one.");

        this.console = console;
        renderer = new TerminalRenderer(console);
        state = new TerminalState(
            prompt,
            maximumHistoryLines,
            maximumInputHistory,
            completionProvider,
            command => commands.Writer.TryWrite(command));
    }

    public CancellationToken StoppingToken => stopSource.Token;

    private bool IsClosed => hasDisposed || stopSource.IsCancellationRequested;

    // Every call from another thread ends up here. Once the terminal is closed, calls are ignored.
    private bool Post(TerminalRequest request)
        => !IsClosed && requests.Writer.TryWrite(request);

    public void SetCompletionProvider(ICompletionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        Post(new SetCompletionProviderRequest(provider));
    }

    public void StartProgress(string label, Func<double> progress)
        => Post(new StartProgressRequest(label, progress));

    public void StopProgress() => Post(StopProgressRequest.Instance);

    public IDisposable ShowLivePanel(LivePanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);

        if (!Post(new ShowLivePanelRequest(panel)))
            return DisposableAction.None;

        return new DisposableAction(() => Post(new HideLivePanelRequest(panel)));
    }

    public void RegisterGlobalHotkey(Hotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);
        Post(new RegisterGlobalHotkeyRequest(hotkey));
    }

    public void QueueCommand(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);

        if (IsClosed)
            return;

        commands.Writer.TryWrite(commandLine);
    }

    public FullScreenSession ShowFullScreen(FullScreenView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        FullScreenSession? session = null;
        session = new FullScreenSession(() => HideFullScreen(session!));

        if (!Post(new ShowFullScreenRequest(view, session)))
            session.Complete();

        return session;
    }

    public Task UpdateFullScreenAsync(FullScreenSession session, FullScreenView view)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(view);

        var request = new UpdateFullScreenRequest(view, session);
        if (!Post(request))
            request.Discard();

        return request.Applied;
    }

    private void HideFullScreen(FullScreenSession session)
    {
        if (!Post(new HideFullScreenRequest(session)))
            session.Complete();
    }

    public Task<string> EditTextAsync(string filename, string content)
    {
        var editor = new TextEditor(filename, content);

        if (!Post(new ShowTextEditorRequest(editor)))
            editor.Cancel();

        return editor.Completed;
    }

    public void SetInputEnabled(bool enabled) => Post(new SetInputEnabledRequest(enabled));

    public void SetPrompt(string prompt) => Post(new SetPromptRequest(prompt));

    public void WriteLine() => WriteLine(string.Empty);

    public void WriteLine(string message) => Append(message, TerminalColors.Output);

    /// <summary>Writes narrative output using the terminal's narrative color.</summary>
    public void WriteNarrativeLine(string message) => Append(message, TerminalColors.Narrative);

    // One request per message, so the lines of a multi-line message are never interleaved with another thread's.
    private void Append(string? message, ConsoleColor color)
        => Post(new AppendLinesRequest(OutputHistory.SplitLines(message), color));

    public void Clear() => Post(ClearRequest.Instance);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref started, 1) != 0)
            throw new InvalidOperationException("The terminal UI loop can only be started once.");

        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopSource.Token);

        var token = linkedSource.Token;

        try
        {
            console.Initialize();
            screenInvalidated = true;

            while (!token.IsCancellationRequested)
            {
                ProcessFrame();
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
            state.FullScreen.Close();
            state.ActiveTextEditor?.Cancel();

            // Whoever waits for a request that never got applied is told so.
            while (requests.Reader.TryRead(out var pending))
                pending.Discard();

            commands.Writer.TryComplete();
            console.Restore();
        }
    }

    /// <summary>
    /// One turn of the UI loop: applies the queued requests, reads the keyboard and redraws if anything changed.
    /// </summary>
    internal void ProcessFrame()
    {
        var changed = ProcessPendingRequests();

        changed |= ProcessKeyboardInput();
        changed |= HasWindowSizeChanged();

        if (changed || screenInvalidated || state.NeedsContinuousRedraw)
        {
            renderer.Render(state);
            screenInvalidated = false;
        }
    }

    public IAsyncEnumerable<string> ReadCommandsAsync(CancellationToken cancellationToken = default)
        => commands.Reader.ReadAllAsync(cancellationToken);

    public void RequestStop()
    {
        if (!stopSource.IsCancellationRequested)
            stopSource.Cancel();
    }

    private bool ProcessPendingRequests()
    {
        var changed = false;

        while (requests.Reader.TryRead(out var request))
        {
            changed |= request.Apply(state);

            // Keys typed while the previous view was awaiting its update belong to that
            // transition, not to the newly displayed view. Discard them at the update
            // boundary so they cannot move or confirm a selection in the next view.
            if (request is UpdateFullScreenRequest)
                DiscardPendingKeyboardInput();
        }

        return changed;
    }

    private void DiscardPendingKeyboardInput()
    {
        while (console.KeyAvailable)
            console.ReadKey();
    }

    private bool ProcessKeyboardInput()
    {
        var changed = false;

        while (console.KeyAvailable)
        {
            var key = console.ReadKey();
            changed |= state.HandleKey(key, Math.Max(1, console.Width - 1), console.Height);
        }

        return changed;
    }

    private bool HasWindowSizeChanged()
    {
        var width = console.Width;
        var height = console.Height;

        if (width == lastWindowWidth && height == lastWindowHeight)
            return false;

        lastWindowWidth = width;
        lastWindowHeight = height;
        return true;
    }

    public ValueTask DisposeAsync()
    {
        if (hasDisposed)
            return ValueTask.CompletedTask;

        hasDisposed = true;

        RequestStop();

        requests.Writer.TryComplete();
        commands.Writer.TryComplete();

        stopSource.Dispose();

        return ValueTask.CompletedTask;
    }
}
