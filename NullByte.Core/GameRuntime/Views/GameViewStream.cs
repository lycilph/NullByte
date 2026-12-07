namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Delivers immutable game snapshots on a dedicated worker, never on the game-state owner.
/// Slow observers see only the newest snapshot; older undelivered ones are coalesced away.
/// </summary>
internal sealed class GameViewStream() : BroadcastStream<GameView>(DeliveryMode.LatestOnly);
