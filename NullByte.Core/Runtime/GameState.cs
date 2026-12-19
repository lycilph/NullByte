namespace NullByte.Core.Runtime;

internal sealed class GameState
{
    public NullByte.Core.Gameplay.Economy.PlayerState Player { get; } = new();
}
