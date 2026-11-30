namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// A scope that runs an action the first time it is disposed.
/// </summary>
internal sealed class DisposableAction : IDisposable
{
    private Action? action;

    public DisposableAction(Action? action) => this.action = action;

    /// <summary>A scope that does nothing.</summary>
    public static IDisposable None { get; } = new DisposableAction(null);

    public void Dispose() => Interlocked.Exchange(ref action, null)?.Invoke();
}
