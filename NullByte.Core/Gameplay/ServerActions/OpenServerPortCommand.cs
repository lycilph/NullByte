using NullByte.Core.Gameplay.Catalogs;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>
/// Opens a server port with the matching program. <paramref name="Port"/> is a
/// port name such as <c>ssh</c>, <c>ftp</c>, <c>smtp</c>, <c>http</c> or <c>sql</c>
/// (case-insensitive). A null hostname targets the player's current server.
/// </summary>
public sealed record OpenServerPortCommand(string Port, string? Hostname = null) : ICommand<PortOpeningResult>;
