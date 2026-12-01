namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Immutable content displayed by the terminal's full-screen view.
/// SelectableLines, when supplied, contains zero-based line indexes into Lines.
/// </summary>
public sealed record FullScreenView(
    string Title,
    IReadOnlyList<string> Lines,
    string Footer = "Arrow keys pan · Page Up/Down scroll · Home reset · Esc close",
    int? FocusX = null,
    int? FocusY = null,
    IReadOnlyList<int>? SelectableLines = null,
    bool WrapLines = false);

/// <summary>
/// Represents an active full-screen view. Its completion task finishes when the user closes it.
/// Interactive views also return the zero-based selected option, or null when canceled.
/// </summary>
public sealed class FullScreenSession : IDisposable
{
    private readonly Action onDispose;
    private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object selectionLock = new();
    private TaskCompletionSource<int?> selection = CreateSelectionSource();
    private int disposed;

    private static TaskCompletionSource<int?> CreateSelectionSource()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal FullScreenSession(Action onDispose)
    {
        this.onDispose = onDispose;
    }

    public Task Closed => closed.Task;

    /// <summary>Completes with the selected option index, or null when the view is closed without a selection.</summary>
    public Task<int?> Selection => selection.Task;

    internal void CompleteSelection(int selectedOptionIndex)
    {
        lock (selectionLock)
            selection.TrySetResult(selectedOptionIndex);
    }

    internal void PrepareForNextSelection()
    {
        lock (selectionLock)
        {
            if (!selection.Task.IsCompleted)
                return;

            selection = CreateSelectionSource();
        }
    }

    internal void Complete(int? selectedOptionIndex = null)
    {
        lock (selectionLock)
            selection.TrySetResult(selectedOptionIndex);

        closed.TrySetResult();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
            onDispose();
    }
}
