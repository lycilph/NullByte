using NullByte.Core.Content;
using NullByte.Core.Contracts;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Programs;

public enum ProgramAvailability
{
    Available,
    AlreadyOwned,
    InsufficientFunds
}

public sealed record PurchaseProgramCommand(string ProgramId) : ICommand<ProgramPurchaseResult>;

public sealed record ProgramPurchaseResult(string ProgramId, string Name, decimal Price);

public sealed record GetProgramCatalogQuery : IQuery<ProgramCatalogView>;

public sealed record ProgramCatalogView(ImmutableArray<ProgramOfferView> Offers);

public sealed record ProgramOfferView(
    string Id,
    string Name,
    string Description,
    decimal Price,
    ImmutableArray<ProgramEffect> Effects,
    bool IsOwned,
    ProgramAvailability Availability);

public sealed record ProgramPurchased(string ProgramId, decimal Price) : GameEvent;
