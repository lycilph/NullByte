using NullByte.Domain;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

public sealed class PurchaseProgramCommandHandler : ICommandHandler<PurchaseProgramCommand, ProgramPurchaseResult>
{
    public CommandResult<ProgramPurchaseResult> Handle(PurchaseProgramCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        var offer = ProgramCatalog.Find(command.ProgramId);
        if (offer is null) return CommandResult<ProgramPurchaseResult>.Rejected("program-not-found", "That program is not available on the dark web.");
        if (state.Player.OwnsProgram(offer.Id)) return CommandResult<ProgramPurchaseResult>.Rejected("program-already-owned", "You already own that program.");
        if (!state.Player.TrySubtractMoney(offer.Price)) return CommandResult<ProgramPurchaseResult>.Rejected("insufficient-funds", $"Not enough money. {offer.Name} costs ${offer.Price:N0}.");
        state.Player.AddProgram(offer.Id);
        return CommandResult<ProgramPurchaseResult>.Success(new ProgramPurchaseResult(offer.Name, offer.Price));
    }
}
