namespace NullByte.Core.Content;

/// <summary>
/// Application-facing operation for loading and validating authored game content.
/// The returned summary deliberately does not expose Content-layer definitions.
/// </summary>
public interface IAuthoredContentLoader
{
    Task<AuthoredContentLoadResult> LoadAndValidateAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Presentation-safe summary of an authored-content load attempt.
/// </summary>
public sealed record AuthoredContentLoadResult(
    bool IsSuccess,
    string ContentDirectory,
    string? ContentId,
    string? ContentVersion,
    int ServerCount,
    int ConnectionCount,
    int CapabilityCount,
    int SystemCount,
    int MilestoneCount,
    int ProgramCount,
    IReadOnlyList<AuthoredContentLoadDiagnostic> Diagnostics);

public sealed record AuthoredContentLoadDiagnostic(string Code, string File, string Path, string Message);
