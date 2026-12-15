namespace NullByte.Content.Activities;

public sealed record ActivityContentValidationError(string Code, string Path, string Message);
