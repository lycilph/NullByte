using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>Schedules and resolves a grow operation against the player's current server.</summary>
public sealed class GrowCommandHandler : ICommandHandler<GrowCommand, GrowResult>
{
    private readonly ServerOperationFormulas formulas;
    private readonly ServerActionMechanics mechanics;

    public GrowCommandHandler(ServerOperationFormulas formulas, ServerActionMechanics mechanics)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        this.mechanics = mechanics ?? throw new ArgumentNullException(nameof(mechanics));
    }

    public CommandResult<GrowResult> Handle(GrowCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<GrowResult>.Rejected("not-connected", "You are not connected to a server.");

        var target = state.Network.GetServer(currentServerId);
        if (!target.HasRootAccess)
            return CommandResult<GrowResult>.Rejected("root-access-required", "Root access is required.");

        var targetId = target.Id;
        var hostname = target.Hostname;
        var duration = formulas.CalculateGrowDuration(state.Player, target);
        return CommandResult<GrowResult>.Pending(context.StartOperation(
            "grow",
            hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var outcome = mechanics.Grow(gameState.Player, currentTarget);
                return new GrowResult(
                    outcome.MoneyGrown,
                    currentTarget.Security,
                    currentTarget.Hostname);
            }));
    }
}
