using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>Schedules and resolves a skill-based hack against the player's current server.</summary>
public sealed class HackCommandHandler : ICommandHandler<HackCommand, HackResult>
{
    private readonly ServerOperationFormulas formulas;
    private readonly ServerActionMechanics mechanics;

    public HackCommandHandler(ServerOperationFormulas formulas, ServerActionMechanics mechanics)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        this.mechanics = mechanics ?? throw new ArgumentNullException(nameof(mechanics));
    }

    public CommandResult<HackResult> Handle(
        HackCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<HackResult>.Rejected("not-connected", "You are not connected to a server.");

        var target = state.Network.GetServer(currentServerId);
        if (!target.HasRootAccess)
            return CommandResult<HackResult>.Rejected("root-access-required", "Root access is required.");

        if (formulas.GetHackingLevel(state.Player) < target.RequiredHackingLevel)
            return CommandResult<HackResult>.Rejected("hacking-level-too-low", "The player's hacking level is too low.");

        var targetId = target.Id;
        var duration = formulas.CalculateHackDuration(state.Player, target);
        return CommandResult<HackResult>.Pending(context.StartOperation(
            "hack",
            target.Hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var outcome = mechanics.Hack(gameState.Player, currentTarget);
                return new HackResult(
                    outcome.Succeeded,
                    outcome.MoneyStolen,
                    currentTarget.Security,
                    currentTarget.Hostname);
            },
            (result, operation) =>
            {
                var fact = new HackCompletedFact(
                    target.Hostname,
                    result.Succeeded,
                    result.MoneyTransferred,
                    result.SecurityAfter);
                operation.PublishFact(fact);
                operation.PublishEvent(sequence => new HackCompletedEvent(
                    sequence,
                    fact.TargetHostname,
                    fact.Succeeded,
                    fact.MoneyTransferred,
                    fact.SecurityAfter));
            }));
    }
}
