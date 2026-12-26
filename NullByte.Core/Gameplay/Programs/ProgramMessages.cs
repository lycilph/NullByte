using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Programs;

public sealed record PurchaseProgramCommand(string ProgramId) : ICommand<ProgramPurchaseResult>;

public sealed record ProgramPurchaseResult(string ProgramId, string Name, decimal Price);

public sealed record GetProgramCatalogQuery : IQuery<ProgramCatalogQueryResult>;

public sealed record ProgramPurchased(string ProgramId, decimal Price) : GameEvent;
