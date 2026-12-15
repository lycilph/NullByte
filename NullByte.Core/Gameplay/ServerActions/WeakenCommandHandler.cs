using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Schedules and resolves a weaken operation against the resolved target server.</summary>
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

        if (command.Threads < 1 || command.Threads > ServerTargetResolver.MaxThreads)
            return CommandResult<WeakenResult>.Rejected("invalid-threads", "Thread count must be between 1 and 1024.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var target, out var code, out var message))
            return CommandResult<WeakenResult>.Rejected(code, message);

        if (!target.HasRootAccess)
            return CommandResult<WeakenResult>.Rejected("root-access-required", "Root access is required.");

        var targetId = target.Id;
        var threads = command.Threads;
        var duration = formulas.CalculateWeakenDuration(state.Player, target);
        return CommandResult<WeakenResult>.Pending(context.StartOperation(
            "weaken",
            target.Hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var outcome = mechanics.Weaken(gameState.Player, currentTarget, threads);
                return new WeakenResult(
                    outcome.SecurityReduced,
                    currentTarget.Security,
                    currentTarget.Hostname);
            }));
    }
}
