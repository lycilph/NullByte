namespace NullByte.Content.Network;

public sealed record NetworkContentValidationError(string Code, string Path, string Message);
