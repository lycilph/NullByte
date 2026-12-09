using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.Core.GameRuntime.Streaming;

/// <summary>
/// Owns everything a game publishes: the latest view, the matching save snapshot, and the view
/// and event streams with their delivery workers. Publication happens on the game-owner thread;
/// the read side is safe from any thread.
/// </summary>
internal sealed class GamePublisher
{
    private const long provisionalSequence = 0;

    private readonly GameEventStream eventStream = new();
    private readonly GameViewStream viewStream = new();
    private readonly Task eventDeliveryTask;
    private readonly Task viewDeliveryTask;
    private GameView current;
    private GameSaveSnapshot saveSnapshot;
    private long nextEventSequence;

    public GamePublisher(GameView initialView, GameSaveSnapshot initialSaveSnapshot)
    {
        ArgumentNullException.ThrowIfNull(initialView);
        ArgumentNullException.ThrowIfNull(initialSaveSnapshot);

        current = initialView;
        saveSnapshot = initialSaveSnapshot;
        eventDeliveryTask = Task.Run(eventStream.RunAsync);
        viewDeliveryTask = Task.Run(viewStream.RunAsync);
    }

    public GameView Current => Volatile.Read(ref current);

    public GameSaveSnapshot SaveSnapshot => Volatile.Read(ref saveSnapshot);

    public IObservable<GameView> Views => viewStream;

    public IObservable<GameEvent> Events => eventStream;

    /// <summary>
    /// Creates an event with a provisional sequence. The real sequence number is assigned
    /// when the event is published.
    /// </summary>
    public static GameEvent StageEvent(Func<long, GameEvent> create)
    {
        ArgumentNullException.ThrowIfNull(create);

        var gameEvent = create(provisionalSequence);

        if (gameEvent is null || gameEvent.Sequence != provisionalSequence)
            throw new InvalidOperationException("The event factory must create an event with the supplied sequence.");

        return gameEvent;
    }

    public void Publish(GameView view, GameSaveSnapshot snapshot, IReadOnlyList<GameEvent> stagedEvents)
    {
        Volatile.Write(ref saveSnapshot, snapshot);
        Volatile.Write(ref current, view);

        if (!viewStream.Publish(view))
            throw new InvalidOperationException("The game snapshot stream is no longer accepting snapshots.");

        foreach (var stagedEvent in stagedEvents)
        {
            // Sequence numbers are assigned here, in publication order, so events discarded
            // with a rejected, failed or pending command never leave gaps.
            var gameEvent = stagedEvent with { Sequence = checked(++nextEventSequence) };
            if (!eventStream.Publish(gameEvent))
                throw new InvalidOperationException("The game event stream is no longer accepting events.");
        }
    }

    /// <summary>
    /// Ends both streams. A faulted game passes its failure so observers receive an error
    /// instead of a normal completion.
    /// </summary>
    public void Complete(Exception? error)
    {
        eventStream.Complete(error);
        viewStream.Complete(error);
    }

    public Task WhenDeliveredAsync() => Task.WhenAll(eventDeliveryTask, viewDeliveryTask);
}
