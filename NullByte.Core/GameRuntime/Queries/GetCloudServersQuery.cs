using System.Collections.Immutable;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Requests cloud-server state, refreshed on activation and after cloud-server commands.</summary>
public sealed record GetCloudServersQuery : IGameQuery<CloudServersView>;

/// <summary>Cloud servers owned by the player and the cost of buying another at each RAM tier.</summary>
public sealed record CloudServersView(
    int ServerCount,
    int MaximumCount,
    ImmutableArray<int> RamTiers,
    ImmutableArray<decimal?> PurchaseCosts,
    ImmutableArray<CloudServerView> Servers);

/// <summary>One cloud server's state.</summary>
public sealed record CloudServerView(
    Guid Id,
    string Hostname,
    double RamGb,
    int? NextRamGb,
    decimal? NextUpgradeCost);

internal sealed class GetCloudServersQueryHandler(CloudServerFormulas formulas)
    : IGameQueryHandler<GetCloudServersQuery, CloudServersView>
{
    public CloudServersView Handle(GetCloudServersQuery query, NullByte.Domain.GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var servers = state.Network.Servers
            .Where(server => server.IsCloudServer)
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server =>
            {
                int? nextRamGb = null;
                decimal? nextUpgradeCost = null;
                if (server.RamGb == Math.Truncate(server.RamGb) && server.RamGb <= int.MaxValue &&
                    CloudServerFormulas.TryGetNextTier((int)server.RamGb, out var nextTier))
                {
                    nextRamGb = nextTier;
                    nextUpgradeCost = ToMoney(formulas.CalculateRamUpgradeCost((int)server.RamGb, nextTier));
                }

                return new CloudServerView(server.Id.Value, server.Hostname, server.RamGb, nextRamGb, nextUpgradeCost);
            })
            .ToImmutableArray();

        var atLimit = servers.Length >= formulas.MaximumCount;
        var purchaseCosts = CloudServerFormulas.RamTiers
            .Select(tier => atLimit ? null : ToMoney(formulas.CalculateServerCost(servers.Length, tier)))
            .ToImmutableArray();

        return new CloudServersView(
            servers.Length,
            formulas.MaximumCount,
            CloudServerFormulas.RamTiers.ToImmutableArray(),
            purchaseCosts,
            servers);
    }

    private static decimal? ToMoney(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0 || amount > (double)decimal.MaxValue) return null;
        try { return checked((decimal)amount); }
        catch (OverflowException) { return null; }
    }
}
