using NullByte.Core.Programs;

namespace NullByte.Core.Services;

/// <summary>The result of a program purchase attempt.</summary>
public sealed record ProgramPurchaseResult(bool Succeeded, string FailureMessage, double Cost, ProgramDefinition? Program)
{
    public static ProgramPurchaseResult Failed(string message) => new(false, message, 0, null);
}
