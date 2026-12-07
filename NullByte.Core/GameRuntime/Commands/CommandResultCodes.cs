namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Stable result codes the runtime itself assigns. Handlers and the actor policy define their own codes.
/// </summary>
public static class CommandResultCodes
{
    /// <summary>A pending command's operation was canceled before it completed.</summary>
    public const string OperationCanceled = "operation-canceled";

    /// <summary>A pending command's operation failed while completing.</summary>
    public const string OperationFailed = "operation-failed";

    /// <summary>A command handler or actor policy threw an unexpected exception.</summary>
    public const string CommandExecutionFailed = "command-execution-failed";
}
