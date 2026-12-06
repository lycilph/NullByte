namespace NullByte.Core.GameRuntime;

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
