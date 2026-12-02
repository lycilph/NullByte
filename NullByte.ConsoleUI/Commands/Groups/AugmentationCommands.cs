using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Services;
using NullByte.Core.Time;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>
/// The commands for augmentations: <c>augmentations</c>, <c>augmentations buy</c> and <c>install</c>.
/// </summary>
/// <remarks>Commands run on the game thread.</remarks>
public sealed class AugmentationCommands : ICommandGroup
{
    private const string ConfirmFlag = "--confirm";

    private readonly AugmentationService augmentations;
    private readonly FactionService factions;
    private readonly PrestigeService prestige;
    private readonly IGameClock clock;
    private readonly HostRequestMailbox hostRequests;
    private readonly IGameOutput output;

    public AugmentationCommands(
        AugmentationService augmentations,
        FactionService factions,
        PrestigeService prestige,
        IGameClock clock,
        HostRequestMailbox hostRequests,
        IGameOutput output)
    {
        this.augmentations = augmentations ?? throw new ArgumentNullException(nameof(augmentations));
        this.factions = factions ?? throw new ArgumentNullException(nameof(factions));
        this.prestige = prestige ?? throw new ArgumentNullException(nameof(prestige));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.hostRequests = hostRequests ?? throw new ArgumentNullException(nameof(hostRequests));
        this.output = output ?? throw new ArgumentNullException(nameof(output));
    }

    public void Register(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition(
            "augmentations",
            "augmentations",
            "Show your augmentations, and what your factions sell.",
            ListAsync)
        { Aliases = ["augs"] });

        registry.Register(new CommandDefinition(
            "augmentations buy",
            "augmentations buy <augmentation> [faction]",
            "Buy an augmentation. It takes effect when you install your augmentations.",
            BuyAsync)
        {
            MinArgs = 1,
            MaxArgs = 2,
            Completions =
            [
                new ArgumentCompletion { ArgumentIndex = 0, Kind = CompletionKind.Augmentation },
                new ArgumentCompletion { ArgumentIndex = 1, Kind = CompletionKind.Faction }
            ]
        });

        registry.Register(new CommandDefinition(
            "install",
            "install [--confirm]",
            "Install the augmentations you have bought. This starts a new run.",
            InstallAsync)
        {
            MinArgs = 0,
            MaxArgs = 1,
            Completions = [new ArgumentCompletion { ArgumentIndex = 0, Values = [ConfirmFlag] }]
        });
    }

    /// <summary>Formats one offer as a line: <c>boost  $1,000  100 rep  available</c>.</summary>
    internal static string FormatOffer(AugmentationOffer offer, double reputationWithSeller)
    {
        var status = offer.Availability switch
        {
            AugmentationAvailability.Available => "can buy",
            AugmentationAvailability.AlreadyOwned => "owned",
            AugmentationAvailability.MissingPrerequisites => $"needs {string.Join(", ", offer.Augmentation.Prerequisites)} first",
            AugmentationAvailability.NeedsReputation => $"needs {offer.Reputation - reputationWithSeller:N0} more reputation",
            AugmentationAvailability.NeedsMoney => "cannot afford",
            _ => string.Empty
        };

        return $"{offer.Augmentation.Name,-22} {ActivityFormatter.FormatMoney(offer.Price),16} {offer.Reputation,9:N0} rep  {status}";
    }

    private Task ListAsync(IReadOnlyList<string> arguments)
    {
        var state = augmentations.State;

        output.WriteLine("Installed:");

        if (state.Installed.Count == 0)
            output.WriteLine("  none");

        foreach (var (name, level) in state.Installed.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            output.WriteLine(level > 1 ? $"  {name} (level {level})" : $"  {name}");

        output.WriteLine("Bought, waiting to be installed:");

        if (state.Queued.Count == 0)
            output.WriteLine("  none");

        foreach (var name in state.Queued)
            output.WriteLine($"  {name}");

        output.WriteLine("For sale:");

        var offers = augmentations.GetOffers()
            .Where(offer => offer.Availability != AugmentationAvailability.AlreadyOwned)
            .ToList();

        if (offers.Count == 0)
        {
            output.WriteLine("  nothing: join a faction to see what it sells (factions)");
            return Task.CompletedTask;
        }

        output.WriteLine($"  {"Augmentation",-22} {"Price",16} {"Reputation",13}  Status");

        foreach (var offer in offers)
            output.WriteLine($"  {FormatOffer(offer, factions.GetReputation(offer.Faction))}   ({offer.Faction})");

        return Task.CompletedTask;
    }

    private Task BuyAsync(IReadOnlyList<string> arguments)
    {
        output.WriteLine(augmentations.Purchase(arguments[0], arguments.ElementAtOrDefault(1)).Message);

        return Task.CompletedTask;
    }

    private Task InstallAsync(IReadOnlyList<string> arguments)
    {
        if (arguments.Any(argument => argument != ConfirmFlag))
        {
            output.WriteLine("Usage: install [--confirm]");
            return Task.CompletedTask;
        }

        if (!prestige.CanInstall)
        {
            output.WriteLine("You have not bought any augmentations. Buy one first (augmentations).");
            return Task.CompletedTask;
        }

        if (arguments.Count == 0)
        {
            WriteWarning();
            return Task.CompletedTask;
        }

        output.WriteLine("Installing augmentations...");

        // Built here, on the game thread, while the current run can still be read. The host then replaces the session.
        hostRequests.Request(new HostRequest.Install(prestige.CreateNextState(), clock.Elapsed));

        return Task.CompletedTask;
    }

    private void WriteWarning()
    {
        output.WriteLine("Installing your augmentations starts a new run.");
        output.WriteLine($"You install: {string.Join(", ", augmentations.State.Queued)}");

        var favor = prestige.GetFavorGains();

        if (favor.Count > 0)
            output.WriteLine($"Your reputation turns into favor: {string.Join(", ", favor.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"+{e.Value:N0} with {e.Key}"))}");

        output.WriteLine("You lose: money, skills, servers and their backdoors, the botnet, cloud servers, running scripts,");
        output.WriteLine("          jobs, reputation and your faction memberships.");
        output.WriteLine("You keep: installed augmentations, favor, the files on your home server and what SYSTEM has told you.");
        output.WriteLine("Run 'install --confirm' to continue.");
    }
}
