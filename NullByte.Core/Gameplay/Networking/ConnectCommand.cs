namespace NullByte.Core.Gameplay.Networking;

/// <summary>Connects the player to a discovered server directly connected to their current server.</summary>
public sealed record ConnectCommand(string Hostname) : ICommand<ConnectResult>;

public sealed record ConnectResult(string Hostname);
