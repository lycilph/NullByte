namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Describes how a command was resolved.
/// </summary>
public enum CommandResultStatus
{
    Pending,
    Succeeded,
    Rejected,
    Failed
}
