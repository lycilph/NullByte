using NullByte.Core.Gameplay.Catalogs;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Grants root access. A null hostname targets the player's current server.</summary>
public sealed record NukeCommand(string? Hostname = null) : ICommand<NukeResult>;
