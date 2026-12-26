using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class BotnetCommands
{
    private const string Usage = "Usage: botnet [buy | upgrade <node> <level|ram|cores>]";

    private readonly IGame game;

    public BotnetCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors() =>
    [
        new(
            "botnet",
            "  botnet [buy | upgrade <node> <level|ram|cores>] Manage passive-income nodes",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.BotnetInspect),
            ExecuteAsync,
            [
                new TerminalArgumentCompletion(new StaticCompletionProvider(["buy", "upgrade"])),
                new TerminalArgumentCompletion(
                    new StaticCompletionProvider([]),
                    static preceding => preceding.Count > 0),
                new TerminalArgumentCompletion(
                    new StaticCompletionProvider(["level", "ram", "cores"]),
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "upgrade", StringComparison.OrdinalIgnoreCase))
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);

        if (arguments.Count == 2 && string.Equals(arguments[1], "buy", StringComparison.OrdinalIgnoreCase))
        {
            var bought = await game.SendAsync(new PurchaseBotnetNodeCommand(), Actor.Terminal, cancellationToken)
                .ConfigureAwait(false);
            if (!bought.IsSuccess)
                return [TerminalFormat.Error(bought.Message ?? "Unable to buy a node.")];
            return
            [
                Output(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Bought node {bought.Value!.NodeIndex} for ${bought.Value.Cost:N2}."))
            ];
        }

        if (arguments.Count == 4 &&
            string.Equals(arguments[1], "upgrade", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(arguments[2], NumberStyles.None, CultureInfo.InvariantCulture, out var index) &&
            TryParseKind(arguments[3], out var kind))
        {
            var upgraded = await game.SendAsync(new UpgradeBotnetNodeCommand(index, kind), Actor.Terminal, cancellationToken)
                .ConfigureAwait(false);
            if (!upgraded.IsSuccess)
                return [TerminalFormat.Error(upgraded.Message ?? "Unable to upgrade the node.")];
            return
            [
                Output(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Upgraded node {index} {arguments[3].ToLowerInvariant()} for ${upgraded.Value!.Cost:N2}."))
            ];
        }

        return [TerminalFormat.Error(Usage)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var botnet = await game.QueryAsync(new GetBotnetQuery(), cancellationToken).ConfigureAwait(false);
        var lines = new List<TerminalEntry>
        {
            new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Botnet: {botnet.Nodes.Length} nodes, ${botnet.ProductionPerSecond:N2}/s, ${botnet.TotalEarned:N2} earned"),
                TerminalEntryKind.System),
            Output($"  Next node: {Cost(botnet.NextNodeCost)}")
        };
        foreach (var node in botnet.Nodes)
        {
            lines.Add(Output(string.Create(
                CultureInfo.InvariantCulture,
                $"  [{node.Index}] level {node.Level}, ram {node.Ram}, cores {node.Cores}, ${node.ProductionPerSecond:N2}/s")));
            lines.Add(Output(
                $"      upgrade: level {Cost(node.LevelUpgradeCost)}, ram {Cost(node.RamUpgradeCost)}, cores {Cost(node.CoresUpgradeCost)}"));
        }

        return lines;
    }

    private static bool TryParseKind(string text, out BotnetUpgradeKind kind) =>
        Enum.TryParse(text, ignoreCase: true, out kind) &&
        Enum.GetNames<BotnetUpgradeKind>().Contains(text, StringComparer.OrdinalIgnoreCase);

    private static string Cost(decimal? cost) =>
        cost is { } value ? string.Create(CultureInfo.InvariantCulture, $"${value:N2}") : "max";

    private static TerminalEntry Output(string text) => new(text, TerminalEntryKind.Output);
}
