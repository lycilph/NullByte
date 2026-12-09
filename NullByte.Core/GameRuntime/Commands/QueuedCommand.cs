using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// What the runtime should do with the work a command staged while it executed.
/// </summary>
internal enum CommandOutcome
{
    /// <summary>The command was rejected or failed: nothing it staged is applied.</summary>
    Discarded,

    /// <summary>The command succeeded: its events, facts and operations are applied.</summary>
    Succeeded,

    /// <summary>The command is waiting on an operation: only its operations are applied.</summary>
    Pending
}

/// <summary>
/// A submitted command travelling through the mailbox, plus the bookkeeping needed to
/// complete the caller's task after the resulting snapshot has been published.
/// </summary>
internal abstract class QueuedCommand(Actor actor)
{
    public Actor Actor { get; } = actor;

    public abstract bool IsPending { get; }

    public abstract CommandOutcome Execute(
        CommandHandlerRegistry handlers,
        IActorPolicy actorPolicy,
        GameState state,
        CommandContext context);

    public abstract bool ResolvePending();

    public abstract void CompleteAfterPublication();

    public abstract void SetUnexpectedFailure();

    public abstract void SetException(Exception exception);

    /// <summary>Completes the caller with a rejected result because the game ended.</summary>
    public abstract void SetShutdown();
}

internal sealed class QueuedCommand<TResult>(
    ICommand<TResult> command,
    Actor actor) : QueuedCommand(actor)
{
    private CommandResult<TResult>? result;

    public TaskCompletionSource<CommandResult<TResult>> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override bool IsPending => result?.PendingTask is { IsCompleted: false };

    public override CommandOutcome Execute(
        CommandHandlerRegistry handlers,
        IActorPolicy actorPolicy,
        GameState state,
        CommandContext context)
    {
        try
        {
            var policyDecision = actorPolicy.Evaluate(Actor, command, state);
            if (!policyDecision.IsAllowed)
            {
                result = CommandResult<TResult>.Rejected(
                    policyDecision.Code!,
                    policyDecision.Message!);
                return CommandOutcome.Discarded;
            }

            var commandResult = handlers.Handle(command, state, context);
            result = commandResult;
            return commandResult.IsSuccess
                ? CommandOutcome.Succeeded
                : commandResult.IsPending
                    ? CommandOutcome.Pending
                    : CommandOutcome.Discarded;
        }
        finally
        {
            context.Complete();
        }
    }

    public override bool ResolvePending()
    {
        if (result?.PendingTask is not { IsCompleted: true } pendingTask)
            return false;

        try
        {
            result = CommandResult<TResult>.Success(pendingTask.GetAwaiter().GetResult());
        }
        catch (OperationCanceledException)
        {
            result = CommandResult<TResult>.Rejected(CommandResultCodes.OperationCanceled, "The operation was canceled.");
        }
        catch
        {
            result = CommandResult<TResult>.Failed(CommandResultCodes.OperationFailed, "The operation could not be completed.");
        }

        return true;
    }

    public override void CompleteAfterPublication()
    {
        if (result?.PendingTask is { IsCompleted: false })
            return;

        if (result?.IsPending == true)
            ResolvePending();

        if (result is not null)
            Completion.TrySetResult(result);
        else
            SetUnexpectedFailure();
    }

    public override void SetUnexpectedFailure() =>
        result = CommandResult<TResult>.Failed(
            CommandResultCodes.CommandExecutionFailed,
            "The command could not be completed.");

    public override void SetException(Exception exception) =>
        Completion.TrySetException(exception);

    public override void SetShutdown() =>
        Completion.TrySetResult(CommandResult<TResult>.Rejected(
            CommandResultCodes.GameShutdown,
            "The game ended before the command completed."));
}
