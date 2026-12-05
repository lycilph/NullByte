namespace NullByte.Core.Simulation;

/// <summary>
/// Provides access to the thread that owns mutable game state.
/// </summary>
/// <remarks>
/// Invoked callbacks receive a cancellation token and should observe it to support cooperative
/// cancellation when the caller cancels or the game loop shuts down.
/// </remarks>
internal interface IGameThread
{
    bool IsGameThread { get; }
    bool IsRunning { get; }

    Task InvokeAsync(Func<CancellationToken, Task> callback, CancellationToken cancellationToken = default);
    Task<T> InvokeAsync<T>(Func<CancellationToken, Task<T>> callback, CancellationToken cancellationToken = default);
}
