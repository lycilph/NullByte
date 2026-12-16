using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Schedules and resolves a backdoor installation on the resolved target server.</summary>
public sealed class BackdoorCommandHandler : ICommandHandler<BackdoorCommand, BackdoorResult>
{
    private readonly ServerOperationFormulas formulas;
    private readonly ServerActionMechanics mechanics;

    public BackdoorCommandHandler(ServerOperationFormulas formulas, ServerActionMechanics mechanics)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        this.mechanics = mechanics ?? throw new ArgumentNullException(nameof(mechanics));
    }

    public CommandResult<BackdoorResult> Handle(BackdoorCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var target, out var code, out var message))
            return CommandResult<BackdoorResult>.Rejected(code, message);

        if (target.HasBackdoor)
            return CommandResult<BackdoorResult>.Rejected("backdoor-already-installed", $"{target.Hostname} already has a backdoor.");
        if (!target.HasRootAccess)
            return CommandResult<BackdoorResult>.Rejected("root-access-required", "Root access is required.");
        if (formulas.GetHackingLevel(state.Player) < target.RequiredHackingLevel)
            return CommandResult<BackdoorResult>.Rejected("hacking-level-too-low", "The player's hacking level is too low.");

        var targetId = target.Id;
        var duration = formulas.CalculateBackdoorDuration(state.Player, target);
        return CommandResult<BackdoorResult>.Pending(context.StartOperation(
            "backdoor",
            target.Hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                mechanics.Backdoor(gameState.Player, currentTarget);
                return new BackdoorResult(currentTarget.Hostname);
            },
            (result, operation) => operation.PublishFact(
                new BackdoorInstalledFact(targetId.Value, result.TargetHostname))));
    }
}
