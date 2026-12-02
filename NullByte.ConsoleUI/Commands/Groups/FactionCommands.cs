using System.Globalization;
using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>
/// The commands for factions: <c>factions</c>, <c>faction info</c>, <c>faction join</c>, <c>faction work</c> and
/// <c>faction donate</c>.
/// </summary>
/// <remarks>Commands run on the game thread.</remarks>
public sealed class FactionCommands : ICommandGroup
{
    private const string WorkUsage = "faction work <faction> <hacking|field|security> [-b]";
    private const string DonateUsage = "faction donate <faction> <amount>";

    private readonly FactionService factions;
    private readonly AugmentationService augmentations;
    private readonly ActivityCommands activityCommands;
    private readonly IGameOutput output;

    public FactionCommands(
        FactionService factions,
        AugmentationService augmentations,
        ActivityCommands activityCommands,
        IGameOutput output)
    {
        this.factions = factions ?? throw new ArgumentNullException(nameof(factions));
        this.augmentations = augmentations ?? throw new ArgumentNullException(nameof(augmentations));
        this.activityCommands = activityCommands ?? throw new ArgumentNullException(nameof(activityCommands));
        this.output = output ?? throw new ArgumentNullException(nameof(output));
    }

    public void Register(CommandRegistry registry)
    {
        // Bare "faction" is the same as "factions".
        registry.Register(new CommandDefinition(
            "factions",
            "factions",
            "List the factions that have invited you, and those you have joined.",
            ListAsync)
        { Aliases = ["faction"] });

        registry.Register(new CommandDefinition(
            "faction info",
            "faction info <faction>",
            "Show a faction: your standing, its work and what it sells.",
            InfoAsync)
        {
            MinArgs = 1,
            MaxArgs = 1,
            Completions = [new ArgumentCompletion { ArgumentIndex = 0, Kind = CompletionKind.Faction }]
        });

        registry.Register(new CommandDefinition(
            "faction join",
            "faction join <faction>",
            "Join a faction that has invited you.",
            JoinAsync)
        {
            MinArgs = 1,
            MaxArgs = 1,
            Completions = [new ArgumentCompletion { ArgumentIndex = 0, Kind = CompletionKind.Faction }]
        });

        registry.Register(new CommandDefinition(
            "faction work",
            WorkUsage,
            "Work for a faction to earn its reputation.",
            WorkAsync)
        {
            MinArgs = 2,
            MaxArgs = 3,
            Completions =
            [
                new ArgumentCompletion { ArgumentIndex = 0, Kind = CompletionKind.Faction },
                new ArgumentCompletion { ArgumentIndex = 1, Values = ["hacking", "field", "security"] }
            ]
        });

        registry.Register(new CommandDefinition(
            "faction donate",
            DonateUsage,
            "Give money to a faction for reputation (needs enough favor with it).",
            DonateAsync)
        {
            MinArgs = 2,
            MaxArgs = 2,
            Completions = [new ArgumentCompletion { ArgumentIndex = 0, Kind = CompletionKind.Faction }]
        });
    }

    private Task ListAsync(IReadOnlyList<string> arguments)
    {
        // Look now, so an invitation that has just become possible is not missed.
        factions.UpdateInvitations();

        var state = factions.State;
        var joined = factions.Catalog.Factions.Where(f => state.IsJoined(f.Name)).ToList();
        var invited = factions.Catalog.Factions.Where(f => state.IsInvited(f.Name)).ToList();
        var others = factions.Catalog.Factions.Where(f => !state.IsJoined(f.Name) && !state.IsInvited(f.Name)).ToList();

        output.WriteLine("Factions");

        output.WriteLine("  Joined:");
        if (joined.Count == 0)
            output.WriteLine("    none");

        foreach (var faction in joined)
        {
            output.WriteLine(
                $"    {faction.Name,-18} reputation {factions.GetReputation(faction.Name),10:N2}   favor {factions.GetFavor(faction.Name):N0}");
        }

        output.WriteLine("  Invitations (join with 'faction join <faction>'):");
        if (invited.Count == 0)
            output.WriteLine("    none");

        foreach (var faction in invited)
            output.WriteLine($"    {faction.Name}");

        output.WriteLine("  Not yet invited:");
        if (others.Count == 0)
            output.WriteLine("    none");

        foreach (var faction in others)
        {
            if (factions.IsBlocked(faction))
            {
                output.WriteLine($"    {faction.Name,-18} closed to you: you have joined an enemy of it");
                continue;
            }

            var missing = factions.GetRequirementStatus(faction).Where(status => !status.Met).Select(status => status.Description);
            output.WriteLine($"    {faction.Name,-18} needs {string.Join(", ", missing)}");
        }

        return Task.CompletedTask;
    }

    private Task InfoAsync(IReadOnlyList<string> arguments)
    {
        if (!factions.Catalog.TryGet(arguments[0], out var faction))
        {
            WriteUnknown(arguments[0]);
            return Task.CompletedTask;
        }

        var state = factions.State;
        var isJoined = state.IsJoined(faction.Name);

        output.WriteLine($"{faction.Name}: {faction.Description}");
        output.WriteLine($"Work: {string.Join(", ", faction.WorkKinds.Select(Word))}");

        if (faction.Enemies.Count > 0)
            output.WriteLine($"Enemies (cannot be joined together with it): {string.Join(", ", faction.Enemies)}");

        if (isJoined)
        {
            var favor = factions.GetFavor(faction.Name);

            output.WriteLine($"Reputation: {factions.GetReputation(faction.Name):N2}");
            output.WriteLine($"Favor: {favor:N0}" + (factions.CanDonateTo(faction.Name)
                ? " (it takes donations: faction donate)"
                : " (it takes donations at more favor)"));
        }
        else if (state.IsInvited(faction.Name))
        {
            output.WriteLine($"It has invited you. Join with 'faction join {faction.Name}'.");
        }
        else
        {
            output.WriteLine("Conditions for an invitation:");

            foreach (var status in factions.GetRequirementStatus(faction))
                output.WriteLine($"  [{(status.Met ? "x" : " ")}] {status.Description}");

            if (factions.IsBlocked(faction))
                output.WriteLine("It is closed to you: you have joined an enemy of it.");
        }

        var sold = augmentations.Catalog.GetOfferedBy(faction.Name);

        if (!isJoined)
        {
            output.WriteLine(sold.Count == 0
                ? "It sells no augmentations."
                : $"Sells: {string.Join(", ", sold.Select(a => a.Name))}");
            return Task.CompletedTask;
        }

        output.WriteLine("Augmentations:");

        foreach (var offer in augmentations.GetOffers(faction.Name))
            output.WriteLine($"  {AugmentationCommands.FormatOffer(offer, factions.GetReputation(faction.Name))}");

        return Task.CompletedTask;
    }

    private Task JoinAsync(IReadOnlyList<string> arguments)
    {
        factions.UpdateInvitations();
        output.WriteLine(factions.Join(arguments[0]).Message);

        return Task.CompletedTask;
    }

    private async Task WorkAsync(IReadOnlyList<string> arguments)
    {
        if (!ActivityArguments.TryParse(arguments, out var request, out var error))
        {
            output.WriteLine(error);
            return;
        }

        if (request.Target is null || request.Detail is null)
        {
            output.WriteLine($"Usage: {WorkUsage}");
            return;
        }

        if (!Enum.TryParse<FactionWorkKind>(request.Detail, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
        {
            output.WriteLine($"Unknown work '{request.Detail}'. The kinds are hacking, field and security.");
            return;
        }

        var mode = request.Background ? ActivityMode.Background : ActivityMode.Focused;

        await activityCommands.BeginAsync(factions.StartWork(request.Target, kind, mode), mode);
    }

    private Task DonateAsync(IReadOnlyList<string> arguments)
    {
        if (!double.TryParse(arguments[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
        {
            output.WriteLine($"'{arguments[1]}' is not an amount. Usage: {DonateUsage}");
            return Task.CompletedTask;
        }

        output.WriteLine(factions.Donate(arguments[0], amount).Message);

        return Task.CompletedTask;
    }

    private void WriteUnknown(string name)
        => output.WriteLine($"Unknown faction '{name}'. Available: {string.Join(", ", factions.Catalog.Factions.Select(f => f.Name))}.");

    private static string Word(FactionWorkKind kind) => kind.ToString().ToLowerInvariant();
}
