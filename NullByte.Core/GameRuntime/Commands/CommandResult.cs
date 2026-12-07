namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// The outcome of processing a command. Expected gameplay rejections are values,
/// while unexpected execution failures are represented separately from rejection.
/// </summary>
public sealed record CommandResult<TResult>
{
    private CommandResult(
        CommandResultStatus status,
        TResult? value,
        string? code,
        string? message,
        Task<TResult>? pendingTask = null)
    {
        Status = status;
        Value = value;
        Code = code;
        Message = message;
        PendingTask = pendingTask;
    }

    public CommandResultStatus Status { get; }

    /// <summary>
    /// The command value when <see cref="Status"/> is <see cref="CommandResultStatus.Succeeded"/>.
    /// </summary>
    public TResult? Value { get; }

    /// <summary>
    /// A stable, machine-readable reason code for rejected or failed commands.
    /// </summary>
    public string? Code { get; }

    /// <summary>
    /// A safe, user-presentable explanation for a rejected or failed command.
    /// </summary>
    public string? Message { get; }

    internal Task<TResult>? PendingTask { get; }

    public bool IsPending => Status == CommandResultStatus.Pending;

    public bool IsSuccess => Status == CommandResultStatus.Succeeded;

    public static CommandResult<TResult> Pending(Task<TResult> completion) =>
        new(CommandResultStatus.Pending, default, null, null,
            completion ?? throw new ArgumentNullException(nameof(completion)));

    public static CommandResult<TResult> Success(TResult value) =>
        new(CommandResultStatus.Succeeded, value, null, null);

    public static CommandResult<TResult> Rejected(string code, string message) =>
        CreateUnsuccessful(CommandResultStatus.Rejected, code, message);

    public static CommandResult<TResult> Failed(string code, string message) =>
        CreateUnsuccessful(CommandResultStatus.Failed, code, message);

    private static CommandResult<TResult> CreateUnsuccessful(
        CommandResultStatus status,
        string code,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new CommandResult<TResult>(status, default, code, message);
    }
}
