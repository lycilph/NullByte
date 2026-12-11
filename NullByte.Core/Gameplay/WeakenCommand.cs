namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed weaken operation against the player's current server.</summary>
public sealed record WeakenCommand : ICommand<WeakenResult>;
