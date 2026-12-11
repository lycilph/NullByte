using System.Collections.Immutable;
using NullByte.Domain.Progression;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

/// <summary>Temporary M7 dark-web catalog; replaced by authored progression content in M8.</summary>
public static class ProgramCatalog
{
    public static ImmutableArray<ProgramOffer> Offers { get; } =
    [
        new(ProgramIds.NetworkMap, "Network Map Software", "Unlocks the discovered network map.", 500m, null),
        new(ProgramIds.BruteSsh, "BruteSSH", "Opens SSH ports.", 1_000m, ServerPort.Ssh),
        new(ProgramIds.FtpCrack, "FTPCrack", "Opens FTP ports.", 10_000m, ServerPort.Ftp),
        new(ProgramIds.RelaySmtp, "relaySMTP", "Opens SMTP ports.", 50_000m, ServerPort.Smtp),
        new(ProgramIds.HttpWorm, "HTTPWorm", "Opens HTTP ports.", 250_000m, ServerPort.Http),
        new(ProgramIds.SqlInject, "SQLInject", "Opens SQL ports.", 1_500_000m, ServerPort.Sql),
        new(ProgramIds.Nuke, "NUKE", "Grants the ability to gain root access after opening enough ports.", 100m, null)
    ];

    public static ProgramOffer? Find(string id) =>
        Offers.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

public sealed record ProgramOffer(string Id, string Name, string Description, decimal Price, ServerPort? OpensPort);
public sealed record ProgramListingView(string Id, string Name, string Description, decimal Price, bool IsOwned);
public sealed record ProgramPurchaseResult(string ProgramName, decimal Price);
public sealed record PortOpeningResult(string Hostname, ServerPort Port, int OpenedPorts, int RequiredPorts);
public sealed record NukeResult(string Hostname);
