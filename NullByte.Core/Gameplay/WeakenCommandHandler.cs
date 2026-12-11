using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>Schedules and resolves a weaken operation against the player's current server.</summary>
public sealed class WeakenCommandHandler : ICommandHandler<WeakenCommand, WeakenResult>
{
    private readonly ServerOperationFormulas formulas;
    private readonly ServerActionMechanics mechanics;

    public WeakenCommandHandler(ServerOperationFormulas formulas, ServerActionMechanics mechanics)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        this.mechanics = mechanics ?? throw new ArgumentNullException(nameof(mechanics));
    }

    public CommandResult<WeakenResult> Handle(WeakenCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<WeakenResult>.Rejected("not-connected", "You are not connected to a server.");

        var target = state.Network.GetServer(currentServerId);
        if (!target.HasRootAccess)
            return CommandResult<WeakenResult>.Rejected("root-access-required", "Root access is required.");

        var targetId = target.Id;
        var hostname = target.Hostname;
        var duration = formulas.CalculateWeakenDuration(state.Player, target);
        return CommandResult<WeakenResult>.Pending(context.StartOperation(
            "weaken",
            hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var outcome = mechanics.Weaken(gameState.Player, currentTarget);
                return new WeakenResult(
                    outcome.SecurityReduced,
                    currentTarget.Security,
                    currentTarget.Hostname);
            }));
    }
}
