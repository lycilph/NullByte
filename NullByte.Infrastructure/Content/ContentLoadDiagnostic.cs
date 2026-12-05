namespace NullByte.Infrastructure.Content;

public sealed record ContentLoadDiagnostic(string Code, string File, string Path, string Message);
