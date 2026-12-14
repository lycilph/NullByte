using NullByte.Core.Narrative;
using NullByte.Domain;

namespace NullByte.Core.Gameplay;

public sealed class AcknowledgeNarrativeDeliveryCommandHandler(NarrativeDeliveryQueue queue)
    : ICommandHandler<AcknowledgeNarrativeDeliveryCommand, bool>
{
    private readonly NarrativeDeliveryQueue queue = queue ?? throw new ArgumentNullException(nameof(queue));

    public CommandResult<bool> Handle(
        AcknowledgeNarrativeDeliveryCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.DeliveryId);

        return queue.Acknowledge(command.DeliveryId)
            ? CommandResult<bool>.Success(true)
            : CommandResult<bool>.Rejected("narrative-delivery-not-pending", "The narrative delivery is no longer pending.");
    }
}
