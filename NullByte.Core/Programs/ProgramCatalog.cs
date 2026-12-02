namespace NullByte.Core.Programs;

/// <summary>Stable definitions of programs available in the game.</summary>
public static class ProgramCatalog
{
    public const string NetworkMapId = "network-map";
    public const string BruteSshId = "brute-ssh";
    public const string FtpCrackId = "ftp-crack";
    public const string RelaySmtpId = "relay-smtp";
    public const string HttpWormId = "http-worm";
    public const string SqlInjectId = "sql-inject";

    private static readonly IReadOnlyList<ProgramDefinition> programs =
    [
        new(NetworkMapId, "Network Map Software", "Unlocks the discovered network topology map.", 500, ProgramCategory.FeatureUnlock),
        new(BruteSshId, "BruteSSH", "Opens a server's SSH port.", 1_000, ProgramCategory.ServerOperation),
        new(FtpCrackId, "FTPCrack", "Opens a server's FTP port.", 10_000, ProgramCategory.ServerOperation),
        new(RelaySmtpId, "relaySMTP", "Opens a server's SMTP port.", 50_000, ProgramCategory.ServerOperation),
        new(HttpWormId, "HTTPWorm", "Opens a server's HTTP port.", 250_000, ProgramCategory.ServerOperation),
        new(SqlInjectId, "SQLInject", "Opens a server's SQL port.", 1_500_000, ProgramCategory.ServerOperation)
    ];

    private static readonly IReadOnlyDictionary<string, ProgramDefinition> byId =
        programs.ToDictionary(program => program.Id, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<ProgramDefinition> All => programs;

    public static bool TryGet(string id, out ProgramDefinition? program)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return byId.TryGetValue(id, out program);
    }
}
