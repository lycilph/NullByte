namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed hack attempt against the player's current server.</summary>
public sealed record HackCommand : ICommand<HackResult>;
