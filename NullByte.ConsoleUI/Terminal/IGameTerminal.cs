using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Terminal;

public interface IGameTerminal : IGameOutput
{
    CancellationToken StoppingToken { get; }

    void StartProgress(string msg, Func<double> progress);
    void StopProgress();

    /// <summary>
    /// Shows a live panel (progress, details and active hotkeys) until the returned scope is disposed.
    /// Hotkeys only work while input is disabled, which is while a command owns the console.
    /// </summary>
    IDisposable ShowLivePanel(LivePanel panel);

    void RegisterGlobalHotkey(Hotkey hotkey);

    /// <summary>Queues a command line for execution by the game command loop.</summary>
    void QueueCommand(string commandLine);

    FullScreenSession ShowFullScreen(FullScreenView view);

    /// <summary>Updates the content of an already-open full-screen view without closing it.</summary>
    Task UpdateFullScreenAsync(FullScreenSession session, FullScreenView view);

    /// <summary>
    /// Opens a full-screen text editor and returns the text the player keeps. The task is canceled if
    /// the terminal stops first. The editor owns the keyboard until it closes.
    /// </summary>
    Task<string> EditTextAsync(string filename, string content);

    void SetPrompt(string prompt);
    void SetInputEnabled(bool enabled);
    void SetCompletionProvider(ICompletionProvider provider);

    IAsyncEnumerable<string> ReadCommandsAsync(CancellationToken cancellationToken = default);
}