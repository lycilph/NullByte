using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Domain;

namespace NullByte.Core.Gameplay.Progression;

public sealed class PurchaseProgramCommandHandler(ProgramCatalog catalog) : ICommandHandler<PurchaseProgramCommand, ProgramPurchaseResult>
{
    private readonly CapabilityAvailability capabilities = new(catalog);
    public CommandResult<ProgramPurchaseResult> Handle(PurchaseProgramCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        var offer = catalog.Find(command.ProgramId);
        if (offer is null) return CommandResult<ProgramPurchaseResult>.Rejected("program-not-found", "That program is not available on the dark web.");
        if (state.Player.OwnsProgram(offer.Id)) return CommandResult<ProgramPurchaseResult>.Rejected("program-already-owned", "You already own that program.");
        if (!capabilities.IsPurchaseConditionMet(state, offer.PurchaseCondition))
            return CommandResult<ProgramPurchaseResult>.Rejected("program-locked", "The requirements for that program have not been met.");
        if (!state.Player.TrySubtractMoney(offer.Price)) return CommandResult<ProgramPurchaseResult>.Rejected("insufficient-funds", $"Not enough money. {offer.Name} costs ${offer.Price:N0}.");
        state.Player.AddProgram(offer.Id);
        return CommandResult<ProgramPurchaseResult>.Success(new ProgramPurchaseResult(offer.Name, offer.Price));
    }
}
