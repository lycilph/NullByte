using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed analysis using the same duration calculation as a hack against the target.</summary>
public sealed class AnalyzeCommandHandler : ICommandHandler<AnalyzeCommand, AnalyzeResult>
{
    private readonly ServerOperationFormulas formulas;

    public AnalyzeCommandHandler()
        : this(CreateDefaultFormulas())
    {
    }

    public AnalyzeCommandHandler(ServerOperationFormulas formulas)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
    }

    public CommandResult<AnalyzeResult> Handle(
        AnalyzeCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        var target = ResolveTarget(command, state);
        if (target is null)
            return CommandResult<AnalyzeResult>.Rejected(
                "server-not-found",
                command.Hostname is null
                    ? "The player is not connected to a server."
                    : $"No server named '{command.Hostname}' was found.");

        if (!state.Player.HasDiscoveredServer(target.Id))
            return CommandResult<AnalyzeResult>.Rejected(
                "server-not-discovered",
                $"Server '{target.Hostname}' has not been discovered.");

        var targetId = target.Id;
        var duration = formulas.CalculateHackDuration(state.Player, target);
        return CommandResult<AnalyzeResult>.Pending(context.StartOperation(
            "analyze",
            target.Hostname,
            duration,
            gameState =>
            {
                var server = gameState.Network.GetServer(targetId);
                return new AnalyzeResult(
                    server.Hostname,
                    server.HasRootAccess,
                    server.Money,
                    server.MaximumMoney,
                    server.Security,
                    server.MinimumSecurity,
                    server.RamGb);
            }));
    }

    private static ServerOperationFormulas CreateDefaultFormulas()
    {
        var balance = new BalanceConfig();
        return new ServerOperationFormulas(balance, new SkillFormulas(balance));
    }

    private static Server? ResolveTarget(AnalyzeCommand command, GameState state)
    {
        if (command.Hostname is null)
        {
            return state.Player.CurrentServerId is { } currentServerId
                ? state.Network.GetServer(currentServerId)
                : null;
        }

        if (string.IsNullOrWhiteSpace(command.Hostname))
            return null;

        return state.Network.FindByHostname(command.Hostname);
    }
}
