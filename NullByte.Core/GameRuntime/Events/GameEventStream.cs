namespace NullByte.Core.GameRuntime.Events;

/// <summary>
/// Delivers events on a dedicated asynchronous worker, never on the game-state owner.
/// Every event is delivered, in order, through an unbounded queue. Events published before the
/// first subscriber attaches (up to <see cref="RetainedBeforeFirstSubscriber"/>) are delivered to
/// that subscriber, so a consumer that subscribes right after a game is created or restored does
/// not miss the events of its first ticks.
/// </summary>
internal sealed class GameEventStream() : BroadcastStream<GameEvent>(DeliveryMode.Ordered, RetainedBeforeFirstSubscriber)
{
    public const int RetainedBeforeFirstSubscriber = 1024;
}
