namespace NullByte.Core.Simulation;

/// <summary>
/// Provides access to the thread that owns mutable game state.
/// </summary>
public interface IGameThread
{
    bool IsGameThread { get; }
    bool IsRunning { get; }

    Task InvokeAsync(Func<Task> callback, CancellationToken cancellationToken = default);
    Task InvokeAsync(Func<CancellationToken, Task> callback, CancellationToken cancellationToken = default);
    Task<T> InvokeAsync<T>(Func<Task<T>> callback, CancellationToken cancellationToken = default);
    Task<T> InvokeAsync<T>(Func<CancellationToken, Task<T>> callback, CancellationToken cancellationToken = default);
}
