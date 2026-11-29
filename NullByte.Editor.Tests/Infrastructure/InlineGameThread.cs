using NullByte.Core.Simulation;

namespace NullByte.Editor.Tests.Infrastructure;

/// <summary>A game thread that runs every callback right away on the calling thread.</summary>
internal sealed class InlineGameThread(bool isRunning = true) : IGameThread
{
    public bool IsGameThread => true;
    public bool IsRunning => isRunning;

    public Task InvokeAsync(Func<Task> callback) => callback();

    public Task<T> InvokeAsync<T>(Func<Task<T>> callback) => callback();
}
