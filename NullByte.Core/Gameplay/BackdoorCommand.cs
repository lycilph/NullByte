namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed backdoor installation. A null hostname targets the player's current server.</summary>
public sealed record BackdoorCommand(string? Hostname = null) : ICommand<BackdoorResult>;
