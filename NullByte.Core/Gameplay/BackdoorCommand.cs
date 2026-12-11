namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed backdoor installation on the player's current server.</summary>
public sealed record BackdoorCommand : ICommand<BackdoorResult>;
