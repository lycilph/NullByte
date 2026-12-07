using NullByte.Core.GameRuntime;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Validates and schedules a basic hack attempt. Gameplay resolution remains in Domain.
/// </summary>
public sealed class HackCommandHandler : ICommandHandler<HackCommand, HackResult>
{
    private readonly HackConfiguration configuration;
    private readonly IRandomSource randomSource;

    public HackCommandHandler(HackConfiguration configuration, IRandomSource randomSource)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(randomSource);
        this.configuration = configuration;
        this.randomSource = randomSource;
    }

    public CommandResult<HackResult> Handle(
        HackCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<HackResult>.Rejected(
                "invalid-target",
                "A target hostname is required.");

        var target = state.Network.FindByHostname(command.Hostname);
        if (target is null)
            return CommandResult<HackResult>.Rejected(
                "server-not-found",
                $"No server named '{command.Hostname}' was found.");

        var targetId = target.Id;
        return CommandResult<HackResult>.Pending(
            context.StartOperation(
                "hack",
                target.Hostname,
                configuration.Duration,
                gameState =>
                {
                    var currentTarget = gameState.Network.GetServer(targetId);
                    var outcome = HackMechanics.Complete(
                        gameState.Player,
                        currentTarget,
                        configuration,
                        randomSource.NextDouble());
                    return new HackResult(
                        outcome.Succeeded,
                        outcome.MoneyTransferred,
                        outcome.SecurityAfter);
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
