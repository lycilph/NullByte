namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Delivers dynamic snapshots on a dedicated worker. Slow observers see only the latest snapshot.
/// </summary>
internal sealed class GameDynamicViewStream() : BroadcastStream<GameDynamicView>(DeliveryMode.LatestOnly);
