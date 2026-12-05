namespace NullByte.Infrastructure.Content;

/// <summary>
/// Indicates that an authored content set could not be loaded as one valid unit.
/// </summary>
public sealed class ContentLoadException : Exception
{
    public ContentLoadException(IReadOnlyList<ContentLoadDiagnostic> diagnostics)
        : base(CreateMessage(diagnostics))
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    public IReadOnlyList<ContentLoadDiagnostic> Diagnostics { get; }

    private static string CreateMessage(IReadOnlyList<ContentLoadDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        return diagnostics.Count == 1
            ? $"Content loading failed: {diagnostics[0].Message}"
            : $"Content loading failed with {diagnostics.Count} diagnostics.";
    }
}
