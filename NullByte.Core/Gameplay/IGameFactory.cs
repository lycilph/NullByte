using NullByte.Core.GameRuntime;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Creates a fresh game session from the application's initial content.
/// </summary>
public interface IGameFactory
{
    IGame CreateNewGame();
}
