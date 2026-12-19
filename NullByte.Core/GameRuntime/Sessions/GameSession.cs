using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;
using System.Diagnostics;

namespace NullByte.Core.GameRuntime.Sessions;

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
        Views = new GameSessionStream<GameDynamicView>(this, game => game.Views, game => game.Current);
        Events = new GameSessionStream<GameEvent>(this, game => game.Events);
    }

    public IGame Current => Volatile.Read(ref current);

    public IGameQueries Queries => Current as IGameQueries
        ?? throw new InvalidOperationException("The active game runtime does not provide typed queries.");

    public IObservable<GameDynamicView> Views { get; }

    public IObservable<GameEvent> Events { get; }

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

            NotifyChanged(replacement);
            try
            {
                await previous.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // Replacement has already committed. Disposal failure must not make
                // the caller believe that the previous session is still active.
                Trace.TraceError("Could not dispose the previous game session: {0}", exception);
            }
        }
        finally
        {
            replacementLock.Release();
        }
    }

    private void NotifyChanged(IGame replacement)
    {
        var handlers = Changed;
        if (handlers is null)
            return;

        foreach (var callback in handlers.GetInvocationList())
        {
            var handler = (Action<IGame>)callback;
            try
            {
                handler(replacement);
            }
            catch (Exception exception)
            {
                Trace.TraceError("A game-session change subscriber failed: {0}", exception);
            }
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
        }
    }
}
