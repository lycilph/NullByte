using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Views;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class CloudCommands
{
    private const string Usage = "Usage: cloud [buy <hostname> <ramGb> | upgrade <hostname> | rename <hostname> <newHostname>]";

    private readonly IGame game;

    public CloudCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "cloud",
            "  cloud [buy <hostname> <ramGb> | upgrade <hostname> | rename <hostname> <newHostname>] Manage cloud servers",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.CloudInspect),
            ExecuteAsync,
            [
                new TerminalArgumentCompletion(components.CloudSubcommands),
                new TerminalArgumentCompletion(
                    components.CloudServerHostnames,
                    static preceding => preceding.Count > 0 &&
                        (string.Equals(preceding[0], "upgrade", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(preceding[0], "rename", StringComparison.OrdinalIgnoreCase))),
                new TerminalArgumentCompletion(
                    components.CloudRamTiers,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "buy", StringComparison.OrdinalIgnoreCase))
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);

        var subcommand = arguments[1];
        if (string.Equals(subcommand, "buy", StringComparison.OrdinalIgnoreCase))
            return await BuyAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (string.Equals(subcommand, "upgrade", StringComparison.OrdinalIgnoreCase))
            return await UpgradeAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (string.Equals(subcommand, "rename", StringComparison.OrdinalIgnoreCase))
            return await RenameAsync(arguments, cancellationToken).ConfigureAwait(false);

        return [TerminalFormat.Error(Usage)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var view = await game.QueryAsync(new GetCloudServersQuery(), cancellationToken).ConfigureAwait(false);
        var lines = new List<TerminalEntry>
        {
            new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Cloud servers: {view.ServerCount}/{view.MaximumCount}"),
                TerminalEntryKind.System)
        };

        for (var index = 0; index < view.RamTiers.Length; index++)
        {
            var tier = view.RamTiers[index];
            var cost = !view.PurchaseCosts.IsDefaultOrEmpty && index < view.PurchaseCosts.Length
                ? view.PurchaseCosts[index]
                : null;
            if (view.ServerCount >= view.MaximumCount)
                lines.Add(Output($"  {tier} GB: limit reached"));
            else if (cost is { } value)
                lines.Add(Output(string.Create(CultureInfo.InvariantCulture, $"  {tier} GB: ${value:N0}")));
            else
                lines.Add(Output($"  {tier} GB: unavailable"));
        }

        lines.Add(new TerminalEntry("Owned cloud servers:", TerminalEntryKind.System));
        if (view.Servers.IsDefaultOrEmpty)
        {
            lines.Add(Output("  none"));
            return lines;
        }

        foreach (var server in view.Servers)
        {
            if (server.NextRamGb is { } nextRamGb)
            {
                lines.Add(Output(server.NextUpgradeCost is { } cost
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"  {server.Hostname} ({server.RamGb} GB) - upgrade to {nextRamGb} GB: ${cost:N0}")
                    : $"  {server.Hostname} ({server.RamGb} GB) - upgrade to {nextRamGb} GB: unavailable"));
            }
            else
            {
                lines.Add(Output($"  {server.Hostname} ({server.RamGb} GB) - maxed"));
            }
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> BuyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 4)
            return [TerminalFormat.Error("Usage: cloud buy <hostname> <ramGb>")];
        if (!int.TryParse(arguments[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ramGb))
            return [TerminalFormat.Error($"Unsupported cloud server RAM tier '{arguments[3]}'.")];

        var result = await game.SendAsync(
            new PurchaseCloudServerCommand(arguments[2], ramGb),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to purchase the cloud server.")];

        var server = result.Value!;
        return
        [
            Output(string.Create(
                CultureInfo.InvariantCulture,
                $"Purchased cloud server {server.Hostname} ({server.RamGb} GB) for ${server.Cost:N0}."))
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> UpgradeAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 3)
            return [TerminalFormat.Error("Usage: cloud upgrade <hostname>")];

        var serverId = await ResolveHostnameAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        if (serverId is null)
            return [TerminalFormat.Error($"Cloud server '{arguments[2]}' was not found.")];

        var result = await game.SendAsync(
            new UpgradeCloudServerCommand(serverId.Value),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to upgrade the cloud server.")];

        var server = result.Value!;
        return
        [
            Output(string.Create(
                CultureInfo.InvariantCulture,
                $"Upgraded cloud server {server.Hostname} to {server.RamGb} GB for ${server.Cost:N0}."))
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> RenameAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 4)
            return [TerminalFormat.Error("Usage: cloud rename <hostname> <newHostname>")];

        var serverId = await ResolveHostnameAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        if (serverId is null)
            return [TerminalFormat.Error($"Cloud server '{arguments[2]}' was not found.")];

        var result = await game.SendAsync(
            new RenameCloudServerCommand(serverId.Value, arguments[3]),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to rename the cloud server.")];

        return [Output($"Renamed cloud server to {result.Value!.Hostname}.")];
    }

    private async Task<ServerId?> ResolveHostnameAsync(string input, CancellationToken cancellationToken)
    {
        var view = await game.QueryAsync(new GetCloudServersQuery(), cancellationToken).ConfigureAwait(false);
        var hostname = input.Trim();
        return view.Servers
            .FirstOrDefault(server => string.Equals(server.Hostname, hostname, StringComparison.OrdinalIgnoreCase))
            ?.ServerId;
    }

    private static TerminalEntry Output(string text) => new(text, TerminalEntryKind.Output);
}
