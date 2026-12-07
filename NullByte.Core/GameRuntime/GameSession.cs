namespace NullByte.Core.GameRuntime;

/// <summary>
/// Owns one active game runtime and disposes the previous runtime after consumers
/// have been notified of a successful replacement.
/// </summary>
public sealed class GameSession : IGameSession
{
    private readonly SemaphoreSlim replacementLock = new(1, 1);
    private IGame current;
    private int disposeStarted;

    public GameSession(IGame initialGame)
    {
        ArgumentNullException.ThrowIfNull(initialGame);
        current = initialGame;
    }

    public IGame Current => Volatile.Read(ref current);

    public event Action<IGame>? Changed;

    public async ValueTask ReplaceAsync(IGame replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        await replacementLock.WaitAsync().ConfigureAwait(false);

        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposeStarted) != 0, this);

            var previous = Current;
            if (ReferenceEquals(previous, replacement))
                return;

            Volatile.Write(ref current, replacement);

            try
            {
                Changed?.Invoke(replacement);
            }
            finally
            {
                await previous.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            replacementLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await replacementLock.WaitAsync().ConfigureAwait(false);

        try
        {
            if (Interlocked.Exchange(ref disposeStarted, 1) != 0)
                return;

            await Current.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            replacementLock.Release();
            replacementLock.Dispose();
        }
    }
}
