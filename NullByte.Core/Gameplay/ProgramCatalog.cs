using System.Collections.Immutable;
using NullByte.Domain.Networking;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

/// <summary>Immutable projection of authored program definitions, mapped to temporary M7 port actions.</summary>
public sealed class ProgramCatalog
{
    public static ProgramCatalog Empty { get; } = new([]);

    public ProgramCatalog(IEnumerable<ProgramOffer> offers)
    {
        ArgumentNullException.ThrowIfNull(offers);
        Offers = offers.ToImmutableArray();
        if (Offers.Any(offer => offer is null))
            throw new ArgumentException("Program catalog entries cannot be null.", nameof(offers));
        if (Offers.Select(offer => offer.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Offers.Length)
            throw new ArgumentException("Program IDs must be unique.", nameof(offers));
    }

    public ImmutableArray<ProgramOffer> Offers { get; }

    public ProgramOffer? Find(string id) =>
        !string.IsNullOrWhiteSpace(id)
            ? Offers.FirstOrDefault(offer => offer.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            : null;

    public static ServerPort? GetOpensPort(string programId) => programId.ToLowerInvariant() switch
    {
        ProgramIds.BruteSsh => ServerPort.Ssh,
        ProgramIds.FtpCrack => ServerPort.Ftp,
        ProgramIds.RelaySmtp => ServerPort.Smtp,
        ProgramIds.HttpWorm => ServerPort.Http,
        ProgramIds.SqlInject => ServerPort.Sql,
        _ => null
    };
}

public sealed record ProgramOffer(
    string Id,
    string Name,
    string Description,
    decimal Price,
    ImmutableArray<string> GrantedCapabilityIds,
    ServerPort? OpensPort);

public sealed record ProgramListingView(string Id, string Name, string Description, decimal Price, bool IsOwned);
public sealed record ProgramPurchaseResult(string ProgramName, decimal Price);
public sealed record PortOpeningResult(string Hostname, ServerPort Port, int OpenedPorts, int RequiredPorts);
public sealed record NukeResult(string Hostname);
