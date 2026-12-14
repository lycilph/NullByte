using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.Gameplay;

/// <summary>Records the player's first status inspection for tutorial progression.</summary>
public sealed record StatusInspectedCommand : ICommand<bool>;

public sealed class StatusInspectedCommandHandler : ICommandHandler<StatusInspectedCommand, bool>
{
    public CommandResult<bool> Handle(StatusInspectedCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        context.PublishFact(new StatusInspectedFact());
        return CommandResult<bool>.Success(true);
    }
}
