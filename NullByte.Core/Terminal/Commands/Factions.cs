using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain.Progression;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Factions : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("factions", "List factions, invitations, reputation and favor.", "factions");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: factions", TerminalOutputKind.System));

        _ = ReportAsync(context);
        return TerminalResult.Continue(new TerminalOutputEntry("Checking faction standings...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportAsync(CommandContext context)
    {
        try
        {
            var invitations = await context.Game.SubmitAsync(
                new EvaluateFactionInvitationsCommand(), CommandContext.TerminalActor).ConfigureAwait(false);
            if (!invitations.IsSuccess)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    invitations.Message ?? "Could not evaluate faction invitations.",
                    TerminalOutputKind.System));
                return;
            }

            var state = await context.Queries.QueryAsync(new GetFactionStateQuery()).ConfigureAwait(false);
            foreach (var faction in state.Factions)
            {
                var standing = faction.IsJoined ? "Member" : faction.IsInvited ? "Invited" : "No invitation";
                context.PublishOutput(new TerminalOutputEntry(
                    $"{faction.Name} [{faction.Id}] — {standing} | Reputation: {faction.Reputation:N2} | Favor: {faction.Favor:N2}"));
            }
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not retrieve faction standings: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class JoinFaction : ICommand, ICommandCompleter
{
    public CommandDescriptor Descriptor { get; } =
        new("join", "Join a faction after receiving an invitation.", "join <faction>",
            Arguments: [new("faction", "Faction identifier.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: join <faction>", TerminalOutputKind.System));

        _ = ReportAsync(context, arguments[0]);
        return TerminalResult.Continue(new TerminalOutputEntry($"Requesting membership in {arguments[0]}...", TerminalOutputKind.Narrative));
    }

    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context)
    {
        if (context.ArgumentIndex != 0)
            return [];

        var state = await context.Queries.QueryAsync(new GetFactionStateQuery(), context.CancellationToken).ConfigureAwait(false);
        return state.Factions
            .Where(faction => faction.IsInvited)
            .OrderBy(faction => faction.Name, StringComparer.OrdinalIgnoreCase)
            .Select(faction => new CommandSuggestion(faction.Name, faction.Id))
            .ToArray();
    }

    private static async Task ReportAsync(CommandContext context, string factionId)
    {
        try
        {
            var result = await context.Game.SubmitAsync(
                new JoinFactionCommand(factionId), CommandContext.TerminalActor).ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess ? $"Joined faction {factionId}." : result.Message ?? $"Could not join {factionId}.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not join {factionId}: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class FactionWork : ICommand, ICommandCompleter
{
    public CommandDescriptor Descriptor { get; } =
        new("factionwork", "Perform hacking, field or security work for a faction.",
            "factionwork <faction> <hacking|field|security>",
            Arguments:
            [
                new("faction", "Faction identifier.", true),
                new("work type", "Faction work type.", true)
            ]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 2 ||
            !Enum.TryParse<FactionWorkKind>(arguments.ElementAtOrDefault(1), true, out var workKind) ||
            !Enum.IsDefined(workKind))
            return TerminalResult.Continue(new TerminalOutputEntry(
                "Usage: factionwork <faction> <hacking|field|security>",
                TerminalOutputKind.System));

        _ = ReportAsync(context, arguments[0], workKind);
        return TerminalResult.Continue(new TerminalOutputEntry(
            $"Starting {workKind.ToString().ToLowerInvariant()} work for {arguments[0]}...",
            TerminalOutputKind.Narrative));
    }

    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context)
    {
        if (context.ArgumentIndex == 0)
        {
            var state = await context.Queries.QueryAsync(new GetFactionStateQuery(), context.CancellationToken).ConfigureAwait(false);
            return state.Factions
                .Where(faction => faction.IsJoined)
                .OrderBy(faction => faction.Name, StringComparer.OrdinalIgnoreCase)
                .Select(faction => new CommandSuggestion(faction.Name, faction.Id))
                .ToArray();
        }

        if (context.ArgumentIndex == 1)
            return Enum.GetValues<FactionWorkKind>()
                .Select(kind => new CommandSuggestion(kind.ToString(), kind.ToString().ToLowerInvariant()))
                .ToArray();

        return [];
    }

    private static async Task ReportAsync(CommandContext context, string factionId, FactionWorkKind workKind)
    {
        try
        {
            var result = await context.Game.SubmitAsync(
                new StartFactionWorkCommand(factionId, workKind), CommandContext.TerminalActor).ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess ? result.Message ?? $"Started faction work for {factionId}." : result.Message ?? "Could not start faction work.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not start faction work: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
