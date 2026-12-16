using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Schedules and resolves a grow operation against the resolved target server.</summary>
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

        if (command.Threads < 1 || command.Threads > ServerTargetResolver.MaxThreads)
            return CommandResult<GrowResult>.Rejected("invalid-threads", "Thread count must be between 1 and 1024.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var target, out var code, out var message))
            return CommandResult<GrowResult>.Rejected(code, message);

        if (!target.HasRootAccess)
            return CommandResult<GrowResult>.Rejected("root-access-required", "Root access is required.");

        var targetId = target.Id;
        var threads = command.Threads;
        var duration = formulas.CalculateGrowDuration(state.Player, target);
        return CommandResult<GrowResult>.Pending(context.StartOperation(
            "grow",
            target.Hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var outcome = mechanics.Grow(gameState.Player, currentTarget, threads);
                return new GrowResult(
                    outcome.MoneyGrown,
                    currentTarget.Security,
                    currentTarget.Hostname);
            }));
    }
}
