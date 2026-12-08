namespace NullByte.Core.Gameplay;

/// <summary>Discovers the servers directly connected to the player's current server.</summary>
public sealed record ScanCommand : ICommand<ScanResult>;

public sealed record ScanResult(string SourceHostname, IReadOnlyList<string> ConnectedHostnames);
