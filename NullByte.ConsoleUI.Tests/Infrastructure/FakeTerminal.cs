using System.Runtime.CompilerServices;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Tests.Infrastructure;

/// <summary>
/// The terminal for tests: it records what is written and lets a test press the hotkeys of the live panel.
/// </summary>
internal sealed class FakeTerminal : IGameTerminal
{
    private readonly List<string> lines = [];

    public CancellationToken StoppingToken => CancellationToken.None;

    /// <summary>The panel that is showing right now, or null.</summary>
    public LivePanel? Panel { get; private set; }

    public FullScreenView? Screen { get; private set; }
    private FullScreenSession? screenSession;
    private readonly List<Hotkey> globalHotkeys = [];
    private readonly Queue<string> queuedCommands = new();

    /// <summary>A snapshot of everything written so far, one entry per row.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (lines)
                return lines.ToArray();
        }
    }

    /// <summary>Everything written so far, one line per row.</summary>
    public string Text
    {
        get
        {
            lock (lines)
                return string.Join('\n', lines);
        }
    }

    public void WriteLine(string message)
    {
        lock (lines)
            lines.Add(message);
    }

    public void WriteNarrativeLine(string message) => WriteLine(message);

    public void WriteLine() => WriteLine(string.Empty);

    public void Clear()
    {
        lock (lines)
            lines.Clear();
    }

    public IDisposable ShowLivePanel(LivePanel panel)
    {
        Panel = panel;
        return new Scope(this, panel);
    }

    /// <summary>Presses a key the way the terminal would: only a matching hotkey of the showing panel reacts.</summary>
    /// <returns>Whether a hotkey reacted.</returns>
    public bool Press(ConsoleKey key, ConsoleModifiers modifiers = 0)
    {
        var info = new ConsoleKeyInfo('\0', key,
            shift: modifiers.HasFlag(ConsoleModifiers.Shift),
            alt: modifiers.HasFlag(ConsoleModifiers.Alt),
            control: modifiers.HasFlag(ConsoleModifiers.Control));

        var globalHotkey = globalHotkeys.FirstOrDefault(h => h.Matches(info));
        if (globalHotkey is not null)
        {
            globalHotkey.Pressed();
            return true;
        }

        if (screenSession is not null)
        {
            if (key == ConsoleKey.Escape)
            {
                var closing = screenSession;
                screenSession = null;
                Screen = null;
                closing.Complete();
                return true;
            }

            return key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow or ConsoleKey.DownArrow
                or ConsoleKey.PageUp or ConsoleKey.PageDown or ConsoleKey.Home;
        }

        var hotkey = Panel?.Hotkeys.FirstOrDefault(h => h.Matches(info));
        hotkey?.Pressed();
        return hotkey is not null;
    }

    public void RegisterGlobalHotkey(Hotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);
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
        Screen = view;
        FullScreenSession? session = null;
        session = new FullScreenSession(() =>
        {
            if (ReferenceEquals(screenSession, session))
            {
                screenSession = null;
                Screen = null;
            }
        });
        screenSession = session;
        return session;
    }

    public void StartProgress(string msg, Func<double> progress) { }
    public void StopProgress() { }
    public void SetPrompt(string prompt) { }
    public void SetInputEnabled(bool enabled) { }

    /// <summary>The text <see cref="EditTextAsync"/> hands back, or null to hand back the text it was given.</summary>
    public string? EditorResult { get; set; }

    /// <summary>The file name and text of the last editor that was opened, or null.</summary>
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
