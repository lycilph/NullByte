namespace NullByte.ConsoleUI.Terminal;

/// <summary>Immutable content displayed by the terminal's full-screen view.</summary>
public sealed record FullScreenView(
    string Title,
    IReadOnlyList<string> Lines,
    string Footer = "Arrow keys pan · Page Up/Down scroll · Home reset · Esc close",
    int? FocusX = null,
    int? FocusY = null,
    IReadOnlySet<int>? InvertedRows = null,
    Func<ConsoleKeyInfo, int, int, FullScreenView?>? KeyHandler = null,
    Action? OnClose = null,
    Func<int, int, FullScreenView>? LayoutFactory = null,
    ConsoleColor Color = ConsoleColor.Green,
    bool HasMatrixRainBackground = false);

/// <summary>Represents an active full-screen view. Its completion task finishes when the user closes it.</summary>
public sealed class FullScreenSession : IDisposable
{
    private readonly Action onDispose;
    private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int disposed;

    internal FullScreenSession(Action onDispose) => this.onDispose = onDispose;
    public Task Closed => closed.Task;
    internal void Complete() => closed.TrySetResult();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
            onDispose();
    }
}
