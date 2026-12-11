namespace NullByte.Core.Gameplay;

public sealed record PurchaseProgramCommand(string ProgramId) : ICommand<ProgramPurchaseResult>;
