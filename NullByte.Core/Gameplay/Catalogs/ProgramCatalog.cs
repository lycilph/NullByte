using NullByte.Core.Conditions;
using NullByte.Core.Gameplay.Progression;
using NullByte.Domain.Networking;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Immutable projection of authored program definitions, mapped to temporary M7 port actions.</summary>
public sealed class ProgramCatalog
{
    public static ProgramCatalog Empty { get; } = new([], GameplayProgressionCatalog.Empty);

    public ProgramCatalog(IEnumerable<ProgramOffer> offers, GameplayProgressionCatalog? progression = null)
    {
        ArgumentNullException.ThrowIfNull(offers);
        Offers = offers.ToImmutableArray();
        Progression = progression ?? GameplayProgressionCatalog.Empty;
        if (Offers.Any(offer => offer is null))
            throw new ArgumentException("Program catalog entries cannot be null.", nameof(offers));
        if (Offers.Select(offer => offer.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Offers.Length)
            throw new ArgumentException("Program IDs must be unique.", nameof(offers));
    }

    public ImmutableArray<ProgramOffer> Offers { get; }

    public GameplayProgressionCatalog Progression { get; }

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
    GameCondition? PurchaseCondition = null);

public sealed record ProgramListingView(string Id, string Name, string Description, decimal Price, bool IsOwned);
public sealed record ProgramPurchaseResult(string ProgramName, decimal Price);
public sealed record PortOpeningResult(string Hostname, string Port, int OpenedPorts, int RequiredPorts);
public sealed record NukeResult(string Hostname);
