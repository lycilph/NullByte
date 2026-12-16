using NullByte.Core.Gameplay.Catalogs;

namespace NullByte.Core.Gameplay.Progression;

public sealed record PurchaseProgramCommand(string ProgramId) : ICommand<ProgramPurchaseResult>;
