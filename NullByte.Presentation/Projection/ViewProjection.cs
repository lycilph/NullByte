using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.Projection;

/// <summary>
/// Subscribes to a game's immutable view stream, projects snapshots off the UI
/// dispatcher, and applies only the latest snapshot through that dispatcher.
/// Disposal unsubscribes and drops queued or future updates.
/// </summary>
public sealed class ViewProjection : IDisposable
{
    private readonly IDispatcher dispatcher;
    private readonly Func<GameView, Action> materialize;
    private readonly Lock gate = new();
    private readonly IDisposable subscription;
    private Action? pendingApply;
    private GameView? pendingView;
    private GameView? lastAppliedView;
    private bool drainScheduled;
    private int disposed;

    private ViewProjection(
        IGame game,
        IDispatcher dispatcher,
        Func<GameView, Action> materialize)
    {
        this.dispatcher = dispatcher;
        this.materialize = materialize;
        subscription = game.Views.Subscribe(OnView);

        Action? initialApply;
        var initial = game.Current;
        lock (gate)
        {
            if (disposed != 0 || ReferenceEquals(lastAppliedView, initial))
                return;

            if (ReferenceEquals(pendingView, initial) && pendingApply is not null)
            {
                initialApply = pendingApply;
                pendingApply = null;
                pendingView = null;
            }
            else
            {
                initialApply = null;
            }

            lastAppliedView = initial;
        }

        initialApply ??= materialize(initial);
        try
        {
            initialApply();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Gets whether the projection has been disposed.</summary>
    public bool IsDisposed => Volatile.Read(ref disposed) != 0;

    public static ViewProjection Bind(
        IGame game,
        IDispatcher dispatcher,
        Action<GameView> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        return Bind(game, dispatcher, static view => view, apply);
    }

    /// <summary>Applies only the latest snapshot through the dispatcher. The apply callback runs during Bind before the returned projection is assigned to the owner's field.</summary>
    public static ViewProjection Bind<T>(
        IGame game,
        IDispatcher dispatcher,
        Func<GameView, T> project,
        Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(apply);

        return new ViewProjection(
            game,
            dispatcher,
            view =>
            {
                var projected = project(view);
                return () => apply(projected);
            });
    }

    /// <summary>
    /// Marshals a late continuation through the projection lifetime. Returns
    /// false if disposed; a queued action is also dropped if disposed first.
    /// </summary>
    public bool TryPost(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Volatile.Read(ref disposed) != 0)
            return false;

        dispatcher.Post(() =>
        {
            if (Volatile.Read(ref disposed) == 0)
                action();
        });
        return true;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed != 0)
                return;
            disposed = 1;
            pendingApply = null;
            pendingView = null;
            drainScheduled = false;
        }

        subscription.Dispose();
    }

    private void OnView(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var apply = materialize(view);
        var schedule = false;
        lock (gate)
        {
            if (disposed != 0)
                return;

            pendingView = view;
            pendingApply = apply;
            if (!drainScheduled)
            {
                drainScheduled = true;
                schedule = true;
            }
        }

        if (schedule)
            dispatcher.Post(Drain);
    }

    private void Drain()
    {
        while (true)
        {
            Action? apply = null;
            lock (gate)
            {
                if (disposed != 0 || pendingApply is null)
                {
                    pendingApply = null;
                    pendingView = null;
                    drainScheduled = false;
                    return;
                }

                apply = pendingApply;
                lastAppliedView = pendingView;
                pendingApply = null;
                pendingView = null;
            }

            try
            {
                apply();
            }
            catch
            {
                lock (gate)
                {
                    pendingApply = null;
                    pendingView = null;
                    drainScheduled = false;
                }
                throw;
            }
        }
    }
}
