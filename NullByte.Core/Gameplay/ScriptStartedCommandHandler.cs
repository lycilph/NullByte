using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.Gameplay;

/// <summary>Publishes the fact for a successfully created script process.</summary>
public sealed class ScriptStartedCommandHandler : ICommandHandler<ScriptStartedCommand, bool>
{
    public CommandResult<bool> Handle(
        ScriptStartedCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.ProcessId <= 0 ||
            string.IsNullOrWhiteSpace(command.Hostname) ||
            string.IsNullOrWhiteSpace(command.Filename) ||
            command.Threads <= 0 ||
            !double.IsFinite(command.RamCost) ||
            command.RamCost < 0)
        {
            return CommandResult<bool>.Rejected("script-start-invalid", "The script start details are invalid.");
        }

        context.PublishFact(new ScriptStartedFact(
            command.ProcessId,
            command.Hostname,
            command.Filename,
            command.Threads,
            command.RamCost));
        return CommandResult<bool>.Success(true);
    }
}
