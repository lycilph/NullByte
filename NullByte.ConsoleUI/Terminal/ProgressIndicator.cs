namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The single-row progress bar that can be shown above the input line.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only. The source function is called
/// on that thread, so it may only read data that is safe to read from another thread.
/// </remarks>
internal sealed class ProgressIndicator
{
    public bool IsRunning { get; private set; }

    public string Label { get; private set; } = string.Empty;

    /// <summary>Gets the function that reports the progress as a fraction from 0 to 1.</summary>
    public Func<double> Source { get; private set; } = () => 1;

    public void Start(string label, Func<double> source)
    {
        Label = label;
        Source = source;
        IsRunning = true;
    }

    public void Stop() => IsRunning = false;
}
