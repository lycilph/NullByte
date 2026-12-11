namespace NullByte.Core.Gameplay;

/// <summary>Grants root access. A null hostname targets the player's current server.</summary>
public sealed record NukeCommand(string? Hostname = null) : ICommand<NukeResult>;
