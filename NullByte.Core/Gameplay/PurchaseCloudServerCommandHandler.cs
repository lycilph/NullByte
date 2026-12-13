using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

public sealed class PurchaseCloudServerCommandHandler(CloudServerFormulas formulas)
    : ICommandHandler<PurchaseCloudServerCommand, CloudServerResult>
{
    public CommandResult<CloudServerResult> Handle(
        PurchaseCloudServerCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<CloudServerResult>.Rejected("cloud-hostname-required", "A hostname is required.");
        if (!CloudServerFormulas.IsSupportedRam(command.RamGb))
            return CommandResult<CloudServerResult>.Rejected("cloud-ram-unsupported", "RAM must be one of the supported tiers: 8, 16, 32, 64, 128 or 256 GB.");
        if (state.Network.FindByHostname(command.Hostname) is not null)
            return CommandResult<CloudServerResult>.Rejected("cloud-hostname-duplicate", $"A server named '{command.Hostname.Trim()}' already exists.");

        var existingCount = state.Network.Servers.Count(server => server.IsCloudServer);
        if (existingCount >= formulas.MaximumCount)
            return CommandResult<CloudServerResult>.Rejected("cloud-limit-reached", $"You can own at most {formulas.MaximumCount} cloud servers.");

        if (state.Player.HomeServerId is not { } homeServerId || !state.Network.Contains(homeServerId))
            return CommandResult<CloudServerResult>.Rejected("cloud-no-home-server", "A cloud server requires a home server.");

        var rawCost = formulas.CalculateServerCost(existingCount, command.RamGb);
        if (!TryConvertCost(rawCost, out var cost))
            return CommandResult<CloudServerResult>.Rejected("cloud-cost-out-of-range", "This cloud server cost exceeds the supported money range.");
        if (!state.Player.TrySubtractMoney(cost))
            return CommandResult<CloudServerResult>.Rejected("insufficient-funds", $"Not enough money. This cloud server costs ${cost:N2}.");

        var server = new Server(
            ServerId.New(),
            command.Hostname.Trim(),
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: command.RamGb,
            hasRootAccess: true,
            baseDifficulty: 1,
            requiredHackingLevel: 1,
            growthParameter: 0,
            hasBackdoor: false,
            isCloudServer: true);

        state.Network.AddServer(server);
        state.Network.Connect(homeServerId, server.Id);
        state.Player.DiscoverServer(server.Id);
        context.PublishFact(new CloudServerPurchasedFact(server.Id.Value, server.Hostname, server.RamGb, cost));
        context.PublishFact(new ServerDiscoveredFact(server.Id.Value, server.Hostname, "cloud-purchase"));
        return CommandResult<CloudServerResult>.Success(new CloudServerResult(server.Id.Value, server.Hostname, command.RamGb, cost));
    }

    private static bool TryConvertCost(double value, out decimal cost)
    {
        try { cost = checked((decimal)value); return value >= 0 && double.IsFinite(value); }
        catch (OverflowException) { cost = 0; return false; }
    }
}
