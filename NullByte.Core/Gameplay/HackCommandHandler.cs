using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Validates and schedules a basic hack attempt. Gameplay resolution remains in Domain.
/// </summary>
public sealed class HackCommandHandler : ICommandHandler<HackCommand, HackOutcome>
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

    public CommandResult<HackOutcome> Handle(
        HackCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<HackOutcome>.Rejected(
                "invalid-target",
                "A target hostname is required.");

        var target = state.Network.FindByHostname(command.Hostname);
        if (target is null)
            return CommandResult<HackOutcome>.Rejected(
                "server-not-found",
                $"No server named '{command.Hostname}' was found.");

        var targetId = target.Id;
        return CommandResult<HackOutcome>.Pending(
            context.StartOperation(
                "hack",
                target.Hostname,
                configuration.Duration,
                gameState =>
                {
                    var currentTarget = gameState.Network.GetServer(targetId);
                    return HackMechanics.Complete(
                        gameState.Player,
                        currentTarget,
                        configuration,
                        randomSource.NextDouble());
                }));
    }
}
