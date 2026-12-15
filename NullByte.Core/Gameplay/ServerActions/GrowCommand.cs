namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>
/// Starts a timed grow operation. A null hostname targets the player's current
/// server; <paramref name="Threads"/> scales growth, security increase and experience.
/// </summary>
public sealed record GrowCommand(string? Hostname = null, int Threads = 1) : ICommand<GrowResult>;
