using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class FactionCommands
{
    private readonly IGame game;

    public FactionCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "factions",
            "  factions             Show factions, invitations and standing",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FactionsInspect),
            ExecuteAsync,
            [
                new TerminalArgumentCompletion(components.FactionSubcommands),
                new TerminalArgumentCompletion(components.FactionIds),
                new TerminalArgumentCompletion(
                    components.FactionWorkKinds,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "work", StringComparison.OrdinalIgnoreCase))
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count < 2)
            return [TerminalFormat.Error(Usage)];

        var subcommand = arguments[1];
        if (string.Equals(subcommand, "info", StringComparison.OrdinalIgnoreCase))
            return await InfoAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (string.Equals(subcommand, "join", StringComparison.OrdinalIgnoreCase))
            return await JoinAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (string.Equals(subcommand, "work", StringComparison.OrdinalIgnoreCase))
            return await WorkAsync(arguments, cancellationToken).ConfigureAwait(false);
        return [TerminalFormat.Error(Usage)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var view = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
        if (view.Factions.IsDefaultOrEmpty)
            return [new TerminalEntry("No factions are defined.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry> { new("Factions", TerminalEntryKind.System) };
        AddGroup(lines, "Joined:", view.Factions.Where(faction => faction.IsJoined),
            faction => $"    {faction.Name} ({faction.Id}) — reputation {FormatNumber(faction.Reputation, "0.00")}, favor {FormatNumber(faction.Favor, "0")}");
        AddGroup(lines, "Invitations (join with 'factions join <id>'):", view.Factions.Where(faction => faction.IsInvited),
            faction => $"    {faction.Name} ({faction.Id})");
        AddGroup(lines, "Not yet invited:", view.Factions.Where(faction => !faction.IsInvited && !faction.IsJoined),
            faction => faction.IsBlockedByEnemy
                ? $"    {faction.Name} ({faction.Id}) — closed to you: you have joined an enemy"
                : $"    {faction.Name} ({faction.Id}) — requires {faction.RequirementsText}");
        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> InfoAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 3)
            return [TerminalFormat.Error("Usage: factions info <faction>")];

        var (faction, view) = await FindFactionAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        if (faction is null)
            return [TerminalFormat.Error($"Unknown faction: '{arguments[2]}'.")];

        var status = faction.IsJoined
            ? "Member"
            : faction.IsInvited
                ? "Invitation received"
                : faction.IsBlockedByEnemy
                    ? "Closed: you have joined an enemy"
                    : "No invitation";
        var enemies = faction.Enemies.IsDefaultOrEmpty
            ? "none"
            : string.Join(", ", faction.Enemies.Select(enemyId =>
                view.Factions.FirstOrDefault(item => string.Equals(item.Id, enemyId, StringComparison.OrdinalIgnoreCase))?.Name
                ?? enemyId));
        var workKinds = faction.WorkKinds.IsDefaultOrEmpty
            ? "none"
            : string.Join(", ", faction.WorkKinds.Select(kind => kind.ToString().ToLowerInvariant()));

        return
        [
            new($"{faction.Name} ({faction.Id})", TerminalEntryKind.Output),
            new(faction.Description, TerminalEntryKind.Output),
            new($"Work: {workKinds}", TerminalEntryKind.Output),
            new($"Enemies: {enemies}", TerminalEntryKind.Output),
            new($"Status: {status}", TerminalEntryKind.Output),
            new($"Reputation: {FormatNumber(faction.Reputation, "0.00")} | Favor: {FormatNumber(faction.Favor, "0")}", TerminalEntryKind.Output),
            new($"Requirements: {faction.RequirementsText}", TerminalEntryKind.Output)
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> JoinAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 3)
            return [TerminalFormat.Error("Usage: factions join <faction>")];

        var (faction, _) = await FindFactionAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        if (faction is null)
            return [TerminalFormat.Error($"Unknown faction: '{arguments[2]}'.")];

        var result = await game.SendAsync(new JoinFactionCommand(faction.Id), Actor.Terminal, cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess
            ? [new TerminalEntry($"Joined {faction.Name}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to join the faction.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> WorkAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count is < 3 or > 4)
            return [TerminalFormat.Error(Usage)];

        FactionWorkKind? requestedKind = null;
        if (arguments.Count == 4)
        {
            if (!Enum.TryParse(arguments[3], ignoreCase: true, out FactionWorkKind workKind) ||
                !Enum.IsDefined(workKind))
            {
                return [TerminalFormat.Error($"Unknown work kind: '{arguments[3]}'.")];
            }
            requestedKind = workKind;
        }

        var (faction, _) = await FindFactionAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        if (faction is null)
            return [TerminalFormat.Error($"Unknown faction: '{arguments[2]}'.")];

        if (requestedKind is { } explicitKind &&
            (faction.WorkKinds.IsDefaultOrEmpty || !faction.WorkKinds.Contains(explicitKind)))
        {
            var offered = faction.WorkKinds.IsDefaultOrEmpty
                ? "none"
                : string.Join(", ", faction.WorkKinds.Select(kind => kind.ToString().ToLowerInvariant()));
            return [TerminalFormat.Error($"{faction.Name} offers: {offered}.")];
        }

        var result = await game.SendAsync(
            new StartFactionWorkCommand(faction.Id, requestedKind, ActivityMode.Focused),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? [new TerminalEntry(
                $"Started {result.Value!.WorkKind.ToString().ToLowerInvariant()} work for {faction.Name}.",
                TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to start faction work.")];
    }

    private async Task<(FactionStandingQueryResult? Faction, FactionsQueryResult View)> FindFactionAsync(
        string input,
        CancellationToken cancellationToken)
    {
        var view = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
        var faction = view.Factions.FirstOrDefault(item =>
            string.Equals(item.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(item.Name, input, StringComparison.OrdinalIgnoreCase));
        return (faction, view);
    }

    private static void AddGroup(
        List<TerminalEntry> lines,
        string heading,
        IEnumerable<FactionStandingQueryResult> factions,
        Func<FactionStandingQueryResult, string> format)
    {
        lines.Add(new TerminalEntry(heading, TerminalEntryKind.System));
        var any = false;
        foreach (var faction in factions)
        {
            any = true;
            lines.Add(new TerminalEntry(format(faction), TerminalEntryKind.Output));
        }
        if (!any)
            lines.Add(new TerminalEntry("    none", TerminalEntryKind.Output));
    }

    private static string FormatNumber(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);

    private const string Usage = "Usage: factions [info <faction> | join <faction> | work <faction> [hacking|field|security]]";
}
