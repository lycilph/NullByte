using System.Runtime.CompilerServices;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Tests.Infrastructure;

/// <summary>The terminal for tests: it records output and lets tests drive full-screen input.</summary>
internal sealed class FakeTerminal : IGameTerminal
{
    private const ConsoleModifiers SignificantHotkeyModifiers = ConsoleModifiers.Control | ConsoleModifiers.Alt;
    private readonly List<string> lines = [];
    public CancellationToken StoppingToken => CancellationToken.None;
    public LivePanel? Panel { get; private set; }
    public FullScreenView? Screen { get; private set; }
    private FullScreenSession? screenSession;
    private readonly List<Hotkey> globalHotkeys = [];
    private readonly Queue<string> queuedCommands = new();

    public IReadOnlyList<string> Lines { get { lock (lines) return lines.ToArray(); } }
    public string Text { get { lock (lines) return string.Join('\\n', lines); } }

    public void WriteLine(string message) { lock (lines) lines.Add(message); }
    public void WriteNarrativeLine(string message) => WriteLine(message);
    public void WriteLine() => WriteLine(string.Empty);
    public void Clear() { lock (lines) lines.Clear(); }

    public IDisposable ShowLivePanel(LivePanel panel)
    {
        Panel = panel;
        return new Scope(this, panel);
    }

    public bool Press(ConsoleKey key, ConsoleModifiers modifiers = 0)
        => Press(new ConsoleKeyInfo('\\0', key,
            modifiers.HasFlag(ConsoleModifiers.Shift),
            modifiers.HasFlag(ConsoleModifiers.Alt),
            modifiers.HasFlag(ConsoleModifiers.Control)));

    public bool Press(char character, ConsoleKey key)
        => Press(new ConsoleKeyInfo(character, key, false, false, false));

    private bool Press(ConsoleKeyInfo info)
    {
        var globalHotkey = globalHotkeys.FirstOrDefault(h => h.Matches(info));
        if (globalHotkey is not null)
        {
            globalHotkey.Pressed();
            return true;
        }

        if (screenSession is not null && Screen is { } screen)
        {
            if (screen.KeyHandler is { } handler)
            {
                var updated = handler(info, 80, 24);
                if (updated is null)
                {
                    Screen = null;
                    screenSession.Complete();
                    screenSession = null;
                    screen.OnClose?.Invoke();
                }
                else
                    Screen = updated;
                return true;
            }

            if (info.Key == ConsoleKey.Escape)
            {
                Screen = null;
                screenSession.Complete();
                screenSession = null;
                screen.OnClose?.Invoke();
                return true;
            }

            return info.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow
                or ConsoleKey.DownArrow or ConsoleKey.PageUp or ConsoleKey.PageDown or ConsoleKey.Home;
        }

        var hotkey = Panel?.Hotkeys.FirstOrDefault(h => h.Matches(info));
        hotkey?.Pressed();
        return hotkey is not null;
    }

    public void RegisterGlobalHotkey(Hotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);
        globalHotkeys.RemoveAll(existing =>
            existing.Key == hotkey.Key &&
            (existing.Modifiers & SignificantHotkeyModifiers) ==
            (hotkey.Modifiers & SignificantHotkeyModifiers));
        globalHotkeys.Add(hotkey);
    }

    public void QueueCommand(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);
        queuedCommands.Enqueue(commandLine);
    }

    public IReadOnlyList<string> TakeQueuedCommands()
    {
        var result = queuedCommands.ToArray();
        queuedCommands.Clear();
        return result;
    }

    public FullScreenSession ShowFullScreen(FullScreenView view)
    {
        if (screenSession is not null)
        {
            Screen?.OnClose?.Invoke();
            screenSession.Complete();
        }

        Screen = view;
        FullScreenSession? session = null;
        session = new FullScreenSession(() =>
        {
            if (ReferenceEquals(screenSession, session))
            {
                screenSession = null;
                Screen = null;
                view.OnClose?.Invoke();
            }
        });
        screenSession = session;
        return session;
    }

    public void StartProgress(string msg, Func<double> progress) { }
    public void StopProgress() { }
    public void SetPrompt(string prompt) { }
    public void SetInputEnabled(bool enabled) { }
    public string? EditorResult { get; set; }
    public (string Filename, string Content)? LastEdit { get; private set; }

    public Task<string> EditTextAsync(string filename, string content)
    {
        LastEdit = (filename, content);
        return Task.FromResult(EditorResult ?? content);
    }

    public async IAsyncEnumerable<string> ReadCommandsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        yield break;
    }

    public void SetCompletionProvider(ICompletionProvider provider) => throw new NotSupportedException();

    private sealed class Scope(FakeTerminal terminal, LivePanel panel) : IDisposable
    {
        public void Dispose()
        {
            if (ReferenceEquals(terminal.Panel, panel))
                terminal.Panel = null;
        }
    }
}
