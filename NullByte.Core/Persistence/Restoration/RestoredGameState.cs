using NullByte.Core.GameRuntime;
using NullByte.Domain;

namespace NullByte.Core.Persistence.Restoration;

/// <summary>
/// A fully reconstructed state bundle that can be used to create a fresh runtime.
/// </summary>
public sealed record RestoredGameState(GameState State, GameClockRestoreState Clock);
