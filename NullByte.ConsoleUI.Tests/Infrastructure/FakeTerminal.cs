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
    private readonly FullScreenController fullScreen = new();

    public CancellationToken StoppingToken => CancellationToken.None;

    /// <summary>The panel that is showing right now, or null.</summary>
    public LivePanel? Panel { get; private set; }

    public FullScreenView? Screen => fullScreen.View;

    private readonly List<Hotkey> globalHotkeys = [];
    private readonly Queue<string> queuedCommands = new();
    private readonly Queue<ConsoleKey> queuedFullScreenKeys = new();

    public Action<FullScreenView>? FullScreenShown { get; set; }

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

    /// <summary>Routes selectable fullscreen views first, then global hotkeys and informational fullscreen views.</summary>
    public bool Press(ConsoleKey key, ConsoleModifiers modifiers = 0)
    {
        var info = new ConsoleKeyInfo('\0', key,
            shift: modifiers.HasFlag(ConsoleModifiers.Shift),
            alt: modifiers.HasFlag(ConsoleModifiers.Alt),
            control: modifiers.HasFlag(ConsoleModifiers.Control));

        if (fullScreen.View?.SelectableLines is { Count: > 0 })
            return fullScreen.HandleKey(info, 79, 24);

        var globalHotkey = globalHotkeys.FirstOrDefault(h => h.Matches(info));
        if (globalHotkey is not null)
        {
            globalHotkey.Pressed();
            return true;
        }

        if (fullScreen.IsActive)
            return fullScreen.HandleKey(info, 79, 24);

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

    /// <summary>Queues keys to be delivered as soon as the next full-screen view is shown.</summary>
    public void QueueFullScreenKeys(params ConsoleKey[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        foreach (var key in keys)
            queuedFullScreenKeys.Enqueue(key);
    }

    public FullScreenSession ShowFullScreen(FullScreenView view)
    {
        FullScreenSession? session = null;
        session = new FullScreenSession(() => fullScreen.Hide(session!));
        fullScreen.Show(view, session);
        FullScreenShown?.Invoke(view);

        // Drive queued input synchronously so command tests do not depend on task scheduling.
        DrainQueuedFullScreenKeys(session);

        return session;
    }

    public Task UpdateFullScreenAsync(FullScreenSession session, FullScreenView view)
    {
        fullScreen.Update(session, view);
        FullScreenShown?.Invoke(view);
        DrainQueuedFullScreenKeys(session);
        return Task.CompletedTask;
    }

    private void DrainQueuedFullScreenKeys(FullScreenSession session)
    {
        while (fullScreen.IsActive && !session.Selection.IsCompleted && queuedFullScreenKeys.TryDequeue(out var key))
            Press(key);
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
