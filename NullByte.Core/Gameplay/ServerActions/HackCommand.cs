namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>
/// Starts a timed hack attempt. A null hostname targets the player's current
/// server; <paramref name="Threads"/> scales amount, security increase and experience.
/// </summary>
public sealed record HackCommand(string? Hostname = null, int Threads = 1) : ICommand<HackResult>;
