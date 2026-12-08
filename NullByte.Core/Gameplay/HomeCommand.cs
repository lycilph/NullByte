namespace NullByte.Core.Gameplay;

/// <summary>Returns the player to their explicitly configured home server.</summary>
public sealed record HomeCommand : ICommand<HomeResult>;

public sealed record HomeResult(string Hostname);
