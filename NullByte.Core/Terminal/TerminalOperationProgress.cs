namespace NullByte.Core.Terminal;

/// <summary>
/// Presentation-neutral progress for an operation initiated by the interactive terminal.
/// </summary>
public sealed record TerminalOperationProgress(
    string Type,
    string Target,
    double Progress);
