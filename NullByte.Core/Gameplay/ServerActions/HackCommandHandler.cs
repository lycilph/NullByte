using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Schedules and resolves a skill-based hack against the resolved target server.</summary>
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

        if (command.Threads < 1 || command.Threads > ServerTargetResolver.MaxThreads)
            return CommandResult<HackResult>.Rejected("invalid-threads", "Thread count must be between 1 and 1024.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var target, out var code, out var message))
            return CommandResult<HackResult>.Rejected(code, message);

        if (!target.HasRootAccess)
            return CommandResult<HackResult>.Rejected("root-access-required", "Root access is required.");

        if (formulas.GetHackingLevel(state.Player) < target.RequiredHackingLevel)
            return CommandResult<HackResult>.Rejected("hacking-level-too-low", "The player's hacking level is too low.");

        var targetId = target.Id;
        var threads = command.Threads;
        var duration = formulas.CalculateHackDuration(state.Player, target);
        return CommandResult<HackResult>.Pending(context.StartOperation(
            "hack",
            target.Hostname,
            duration,
            gameState =>
            {
                var currentTarget = gameState.Network.GetServer(targetId);
                var guaranteeSuccess = !gameState.Progression.HasResolvedHackAttempt;
                var outcome = mechanics.Hack(gameState.Player, currentTarget, threads, guaranteeSuccess);
                gameState.Progression.MarkHackAttemptResolved();
                return new HackResult(
                    outcome.Succeeded,
                    outcome.MoneyStolen,
                    currentTarget.Security,
                    currentTarget.Hostname);
            },
            (result, operation) =>
            {
                var fact = new HackCompletedFact(
                    result.TargetHostname,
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
