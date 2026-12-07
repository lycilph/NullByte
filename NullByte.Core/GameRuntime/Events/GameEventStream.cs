namespace NullByte.Core.GameRuntime.Events;

/// <summary>
/// Delivers events on a dedicated asynchronous worker, never on the game-state owner.
/// Every event is delivered, in order, through an unbounded queue.
/// </summary>
internal sealed class GameEventStream() : BroadcastStream<GameEvent>(DeliveryMode.Ordered);
