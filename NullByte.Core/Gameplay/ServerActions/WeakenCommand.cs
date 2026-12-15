namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>
/// Starts a timed weaken operation. A null hostname targets the player's current
/// server; <paramref name="Threads"/> scales the security decrease and experience.
/// </summary>
public sealed record WeakenCommand(string? Hostname = null, int Threads = 1) : ICommand<WeakenResult>;
