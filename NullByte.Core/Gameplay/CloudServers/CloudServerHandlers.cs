using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Gameplay.CloudServers;

internal static class CloudServerHandlers
{
    public static CommandResult<CloudServerResult> Handle(
        PurchaseCloudServerCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return Rejected("cloud-hostname-required", "A cloud server hostname is required.");
        var hostname = command.Hostname.Trim();

        if (!CloudServerFormulas.IsSupportedRam(command.RamGb))
        {
            return Rejected(
                "cloud-ram-unsupported",
                $"Cloud server RAM must be one of: {FormatTiers()} GB.");
        }

        if (context.Network.Find(hostname) is not null)
            return Rejected("cloud-hostname-duplicate", $"Hostname '{hostname}' is already in use.");

        var existingCount = context.Network.Servers.Count(server => server.IsCloudServer);
        if (existingCount >= context.Balance.CloudServerMaxCount)
        {
            return Rejected(
                "cloud-limit-reached",
                $"The cloud server limit of {context.Balance.CloudServerMaxCount} has been reached.");
        }

        var homeServerId = context.Player.HomeServerId;
        if (context.Network.Find(homeServerId) is null)
            return Rejected("cloud-no-home-server", "The home server does not exist.");

        if (!CloudServerFormulas.TryCalculatePurchaseCost(existingCount, command.RamGb, context.Balance, out var cost))
            return Rejected("cloud-cost-out-of-range", "The cloud server cost is out of range.");

        if (context.Player.Money < cost)
        {
            return Rejected(
                "insufficient-funds",
                string.Create(CultureInfo.InvariantCulture, $"A {command.RamGb} GB cloud server costs ${cost:N0}."));
        }

        var serverId = GenerateServerId(context.Network);
        var definition = CloudServerFormulas.CreateDefinition(serverId, hostname, command.RamGb);
        var server = context.Network.AddCloudServer(definition);
        context.Network.Connect(homeServerId, server.Id);
        context.Player.Discover(server.Id);
        context.Player.Money -= cost;
        context.Emit(new CloudServerPurchased(server.Id, server.Hostname, command.RamGb, cost));
        return CommandResult<CloudServerResult>.Success(
            new CloudServerResult(server.Id, server.Hostname, command.RamGb, cost));
    }

    public static CommandResult<CloudServerResult> Handle(
        UpgradeCloudServerCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        var server = context.Network.Find(command.ServerId);
        if (server is null || !server.IsCloudServer)
            return Rejected("cloud-server-not-found", $"Cloud server '{command.ServerId}' was not found.");

        var currentRam = (int)server.RamGb;
        var nextRam = CloudServerFormulas.GetNextRamGb(server.RamGb);
        if (nextRam is null)
            return Rejected("cloud-ram-maxed", $"Cloud server '{server.Hostname}' is already at maximum RAM.");

        var cost = CloudServerFormulas.CalculateNextUpgradeCost(currentRam, context.Balance);
        if (cost is null)
            return Rejected("cloud-cost-out-of-range", "The cloud server upgrade cost is out of range.");

        if (context.Player.Money < cost.Value)
        {
            return Rejected(
                "insufficient-funds",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Upgrading '{server.Hostname}' to {nextRam} GB costs ${cost.Value:N0}."));
        }

        context.Player.Money -= cost.Value;
        server.UpgradeRam(nextRam.Value);
        context.Emit(new CloudServerUpgraded(
            server.Id,
            server.Hostname,
            currentRam,
            nextRam.Value,
            cost.Value));
        return CommandResult<CloudServerResult>.Success(
            new CloudServerResult(server.Id, server.Hostname, nextRam.Value, cost.Value));
    }

    public static CommandResult<CloudServerResult> Handle(
        RenameCloudServerCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        var server = context.Network.Find(command.ServerId);
        if (server is null || !server.IsCloudServer)
            return Rejected("cloud-server-not-found", $"Cloud server '{command.ServerId}' was not found.");

        if (string.IsNullOrWhiteSpace(command.NewHostname))
            return Rejected("cloud-hostname-required", "A cloud server hostname is required.");
        var hostname = command.NewHostname.Trim();

        var existing = context.Network.Find(hostname);
        if (existing is not null && existing.Id != server.Id)
            return Rejected("cloud-hostname-duplicate", $"Hostname '{hostname}' is already in use.");

        var previousHostname = server.Hostname;
        context.Network.Rename(server.Id, hostname);
        context.Emit(new CloudServerRenamed(server.Id, hostname, previousHostname));
        return CommandResult<CloudServerResult>.Success(
            new CloudServerResult(server.Id, hostname, (int)server.RamGb, 0m));
    }

    public static CloudServersQueryResult Handle(GetCloudServersQuery query, IGameQueryContext context)
    {
        var snapshot = CreateSnapshot(context.Network, context.Balance);
        return new CloudServersQueryResult(
            snapshot.ServerCount,
            snapshot.MaximumCount,
            snapshot.RamTiers,
            snapshot.PurchaseCosts,
            snapshot.Servers
                .Select(server => new CloudServerQueryResult(
                    server.ServerId,
                    server.Hostname,
                    server.RamGb,
                    server.NextRamGb,
                    server.NextUpgradeCost))
                .ToImmutableArray());
    }

    public static CloudServersView CreateView(INetworkStateView network, BalanceConfig balance)
    {
        var snapshot = CreateSnapshot(network, balance);
        return new CloudServersView(
            snapshot.ServerCount,
            snapshot.MaximumCount,
            snapshot.RamTiers,
            snapshot.PurchaseCosts,
            snapshot.Servers
                .Select(server => new CloudServerView(
                    server.ServerId,
                    server.Hostname,
                    server.RamGb,
                    server.NextRamGb,
                    server.NextUpgradeCost))
                .ToImmutableArray());
    }

    private static CloudServersSnapshot CreateSnapshot(INetworkStateView network, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(balance);

        var cloudServers = network.Servers.Where(server => server.IsCloudServer).ToArray();
        var serverCount = cloudServers.Length;
        var maximumCount = balance.CloudServerMaxCount;
        var tiers = CloudServerFormulas.RamTiers;
        var costs = ImmutableArray.CreateBuilder<decimal?>(tiers.Length);
        foreach (var tier in tiers)
        {
            if (serverCount >= maximumCount)
            {
                costs.Add(null);
                continue;
            }

            costs.Add(CloudServerFormulas.TryCalculatePurchaseCost(serverCount, tier, balance, out var cost)
                ? cost
                : null);
        }

        var servers = cloudServers
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ThenBy(server => server.Id.Value)
            .Select(server =>
            {
                var ramGb = (int)server.RamGb;
                var nextRamGb = CloudServerFormulas.GetNextRamGb(ramGb);
                var nextCost = nextRamGb is null
                    ? null
                    : CloudServerFormulas.CalculateNextUpgradeCost(ramGb, balance);
                return new CloudServerRow(
                    server.Id,
                    server.Hostname,
                    ramGb,
                    nextRamGb,
                    nextCost);
            })
            .ToImmutableArray();

        return new CloudServersSnapshot(
            serverCount,
            maximumCount,
            tiers,
            costs.MoveToImmutable(),
            servers);
    }

    private sealed record CloudServersSnapshot(
        int ServerCount,
        int MaximumCount,
        ImmutableArray<int> RamTiers,
        ImmutableArray<decimal?> PurchaseCosts,
        ImmutableArray<CloudServerRow> Servers);

    private sealed record CloudServerRow(
        ServerId ServerId,
        string Hostname,
        int RamGb,
        int? NextRamGb,
        decimal? NextUpgradeCost);

    private static ServerId GenerateServerId(NetworkState network)
    {
        while (true)
        {
            var candidate = new ServerId(Guid.NewGuid());
            if (network.Find(candidate) is null)
                return candidate;
        }
    }

    private static string FormatTiers() =>
        string.Join(", ", CloudServerFormulas.RamTiers.Select(tier => tier.ToString(CultureInfo.InvariantCulture)));

    private static CommandResult<CloudServerResult> Rejected(string code, string message) =>
        CommandResult<CloudServerResult>.Rejected(code, message);
}
