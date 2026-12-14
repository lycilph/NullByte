using NullByte.Domain;
using NullByte.Core.Narrative;

namespace NullByte.Core.Persistence.Restoration;

/// <summary>
/// A fully reconstructed state bundle that can be used to create a fresh runtime.
/// </summary>
/// <param name="RandomState">
/// The saved position of the game's random sequence, or null for saves that predate it, which
/// continue with a fresh sequence.
/// </param>
public sealed record RestoredGameState(GameState State, GameClockRestoreState Clock, ulong? RandomState = null, NarrativeDeliveryQueueSnapshot? NarrativeDeliveries = null);
