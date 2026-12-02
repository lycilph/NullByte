namespace NullByte.Core.Programs;

/// <summary>A kind of network port a server can expose, and the program that opens it.</summary>
/// <param name="Id">Stable lowercase ID, used in data, saves and commands (for example <c>ssh</c>).</param>
/// <param name="Name">Display name.</param>
/// <param name="Number">The conventional port number, for flavor.</param>
/// <param name="ProgramId">The ID of the program the player must own to open this port.</param>
public sealed record PortDefinition(string Id, string Name, int Number, string ProgramId);

/// <summary>
/// Stable definitions of the ports servers can expose. Which ports a server exposes, and how many of them
/// must be open before it can be nuked, is data on the server itself.
/// </summary>
public static class PortCatalog
{
    public const string Ssh = "ssh";
    public const string Ftp = "ftp";
    public const string Smtp = "smtp";
    public const string Http = "http";
    public const string Sql = "sql";

    private static readonly IReadOnlyList<PortDefinition> ports =
    [
        new(Ssh, "SSH", 22, ProgramCatalog.BruteSshId),
        new(Ftp, "FTP", 21, ProgramCatalog.FtpCrackId),
        new(Smtp, "SMTP", 25, ProgramCatalog.RelaySmtpId),
        new(Http, "HTTP", 80, ProgramCatalog.HttpWormId),
        new(Sql, "SQL", 1433, ProgramCatalog.SqlInjectId)
    ];

    private static readonly IReadOnlyDictionary<string, PortDefinition> byId =
        ports.ToDictionary(port => port.Id, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<PortDefinition> All => ports;

    public static bool TryGet(string id, out PortDefinition? port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return byId.TryGetValue(id, out port);
    }
}
