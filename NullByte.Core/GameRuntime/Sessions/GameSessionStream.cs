namespace NullByte.Core.GameRuntime.Sessions;

/// <summary>
/// A stream that stays valid across game replacement. Every subscriber is attached to the stream of the
/// game that is current when it subscribes, and is moved to the replacement game's stream when the session
/// replaces its game. Consumers therefore subscribe once instead of resubscribing on every replacement.
/// </summary>
/// <remarks>
/// <para>
/// When the game is replaced, the optional <c>seed</c> value of the new game is emitted first (for example
/// its current view) so that consumers can reset to the new state. Nothing is replayed on the initial
/// subscription, which matches the behaviour of the underlying game streams.
/// </para>
/// <para>
/// Completion of an individual game's stream is not forwarded, because the session outlives its games.
/// Notifications from a replaced game are dropped once the switch has happened.
/// </para>
/// </remarks>
internal sealed class GameSessionStream<T>(
    IGameSession session,
    Func<IGame, IObservable<T>> select,
    Func<IGame, T>? seed = null) : IObservable<T>
{
    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return new Subscription(session, select, seed, observer);
    }

    private sealed class Subscription : IDisposable
    {
        private readonly IGameSession session;
        private readonly Func<IGame, IObservable<T>> select;
        private readonly Func<IGame, T>? seed;
        private readonly IObserver<T> observer;
        private readonly object gate = new();
        private IDisposable? inner;
        private IGame? attachedGame;
        private int generation;
        private int disposed;

        public Subscription(
            IGameSession session,
            Func<IGame, IObservable<T>> select,
            Func<IGame, T>? seed,
            IObserver<T> observer)
        {
            this.session = session;
            this.select = select;
            this.seed = seed;
            this.observer = observer;

            // Register for replacement first so that a replacement racing with the initial attach is not missed.
            session.Changed += OnChanged;
            Attach(session.Current, emitSeed: false);
        }

        public void Dispose()
        {
            IDisposable? toDispose;
            lock (gate)
            {
                if (Interlocked.Exchange(ref disposed, 1) != 0)
                    return;

                toDispose = inner;
                inner = null;
                attachedGame = null;
            }

            session.Changed -= OnChanged;
            toDispose?.Dispose();
        }

        private void OnChanged(IGame game) => Attach(game, emitSeed: true);

        private void Attach(IGame game, bool emitSeed)
        {
            int token;
            IDisposable? previous;
            lock (gate)
            {
                if (Volatile.Read(ref disposed) != 0
                    || ReferenceEquals(attachedGame, game)
                    || !ReferenceEquals(game, session.Current))
                    return;

                previous = inner;
                inner = null;
                attachedGame = game;
                token = Interlocked.Increment(ref generation);
            }

            previous?.Dispose();

            if (emitSeed && seed is not null)
                EmitSeed(game, token);

            var subscription = select(game).Subscribe(new Forwarder(this, token));
            lock (gate)
            {
                if (Volatile.Read(ref disposed) != 0 || Volatile.Read(ref generation) != token)
                {
                    subscription.Dispose();
                    return;
                }

                inner = subscription;
            }
        }

        private void EmitSeed(IGame game, int token)
        {
            T value;
            try
            {
                value = seed!(game);
            }
            catch (ObjectDisposedException)
            {
                // The game was replaced again before its seed could be read; the next replacement re-seeds.
                return;
            }

            Emit(token, value);
        }

        private bool IsCurrent(int token) =>
            Volatile.Read(ref disposed) == 0 && Volatile.Read(ref generation) == token;

        private void Emit(int token, T value)
        {
            if (IsCurrent(token))
                observer.OnNext(value);
        }

        private void Fail(int token, Exception error)
        {
            if (!IsCurrent(token))
                return;

            observer.OnError(error);
            Dispose();
        }

        private sealed class Forwarder(Subscription owner, int token) : IObserver<T>
        {
            public void OnNext(T value) => owner.Emit(token, value);

            public void OnError(Exception error) => owner.Fail(token, error);

            public void OnCompleted()
            {
                // A finished game does not finish the session; the session either switches to a new game
                // or has no further notifications to deliver.
            }
        }
    }
}
