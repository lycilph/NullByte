using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay.CloudServers;

public sealed class UpgradeCloudServerCommandHandler(CloudServerFormulas formulas)
    : ICommandHandler<UpgradeCloudServerCommand, CloudServerResult>
{
    public CommandResult<CloudServerResult> Handle(
        UpgradeCloudServerCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        var serverId = new ServerId(command.ServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<CloudServerResult>.Rejected("cloud-server-not-found", "There is no such cloud server.");

        var server = state.Network.GetServer(serverId);
        if (!server.IsCloudServer)
            return CommandResult<CloudServerResult>.Rejected("cloud-server-not-found", "There is no such cloud server.");

        if (server.RamGb != Math.Truncate(server.RamGb) || server.RamGb > int.MaxValue ||
            !CloudServerFormulas.TryGetNextTier((int)server.RamGb, out var nextRamGb))
            return CommandResult<CloudServerResult>.Rejected("cloud-ram-maxed", "This cloud server is already at its maximum RAM tier.");

        var rawCost = formulas.CalculateRamUpgradeCost((int)server.RamGb, nextRamGb);
        if (!TryConvertCost(rawCost, out var cost))
            return CommandResult<CloudServerResult>.Rejected("cloud-cost-out-of-range", "This upgrade cost exceeds the supported money range.");
        if (!state.Player.TrySubtractMoney(cost))
            return CommandResult<CloudServerResult>.Rejected("insufficient-funds", $"Not enough money. This upgrade costs ${cost:N2}.");

        server.UpgradeRam(nextRamGb);
        return CommandResult<CloudServerResult>.Success(new CloudServerResult(server.Id.Value, server.Hostname, nextRamGb, cost));
    }

    private static bool TryConvertCost(double value, out decimal cost)
    {
        try { cost = checked((decimal)value); return value >= 0 && double.IsFinite(value); }
        catch (OverflowException) { cost = 0; return false; }
    }
}
