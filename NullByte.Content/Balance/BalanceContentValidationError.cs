namespace NullByte.Content.Balance;

public sealed record BalanceContentValidationError(string Code, string Path, string Message);
