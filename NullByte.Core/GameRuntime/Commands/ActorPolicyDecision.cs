namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// The result of evaluating an actor's permission to execute a command.
/// </summary>
public sealed record ActorPolicyDecision
{
    private ActorPolicyDecision(bool isAllowed, string? code, string? message)
    {
        IsAllowed = isAllowed;
        Code = code;
        Message = message;
    }

    public bool IsAllowed { get; }

    public string? Code { get; }

    public string? Message { get; }

    public static ActorPolicyDecision Allow() => new(true, null, null);

    public static ActorPolicyDecision Reject(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new ActorPolicyDecision(false, code, message);
    }
}
