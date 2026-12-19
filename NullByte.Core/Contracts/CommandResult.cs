namespace NullByte.Core.Contracts;

public sealed record CommandResult<TResult>
{
    public bool IsSuccess { get; private init; }

    public TResult? Value { get; private init; }

    public string? RejectionCode { get; private init; }

    public string? Message { get; private init; }

    public static CommandResult<TResult> Success(TResult value) => new()
    {
        IsSuccess = true,
        Value = value
    };

    public static CommandResult<TResult> Rejected(string code, string message) => new()
    {
        RejectionCode = code,
        Message = message
    };

    public static CommandResult<TResult> Failed(string message) => new()
    {
        Message = message
    };
}
