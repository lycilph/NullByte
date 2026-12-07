using NullByte.Core.GameRuntime;
using NullByte.Core.Persistence;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Creates a fresh game session from the application's initial content.
/// </summary>
public interface IGameFactory
{
    IGame CreateNewGame();

    /// <summary>Creates a fresh runtime from an already validated restored state.</summary>
    IGame CreateRestoredGame(RestoredGameState restoredGame);
}
