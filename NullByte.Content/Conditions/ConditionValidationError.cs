namespace NullByte.Content.Conditions;

public sealed record ConditionValidationError(string Code, string Path, string Message);
