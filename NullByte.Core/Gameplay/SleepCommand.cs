using NullByte.Domain;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Waits for the given amount of game time. Implemented as a timed operation,
/// so it respects pause and game speed and can be canceled by its owner.
/// </summary>
public sealed record SleepCommand(TimeSpan Duration) : ICommand<bool>;

public sealed class SleepCommandHandler : ICommandHandler<SleepCommand, bool>
{
    public CommandResult<bool> Handle(SleepCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.Duration <= TimeSpan.Zero)
            return CommandResult<bool>.Rejected("invalid-duration", "Sleep duration must be positive.");

        return CommandResult<bool>.Pending(context.StartOperation(
            "sleep",
            "game time",
            command.Duration,
            _ => true));
    }
}
