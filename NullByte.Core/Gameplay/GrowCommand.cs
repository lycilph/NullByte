namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed grow operation against the player's current server.</summary>
public sealed record GrowCommand : ICommand<GrowResult>;
