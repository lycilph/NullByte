using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Presentation.Persistence;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SystemCommands
{
    private const string ResetUsage = "Usage: reset <tutorial|freeplay> [--confirm]";
    private readonly IGame game;
    private readonly ScriptRunner scripts;
    private readonly Action? exitApplication;
    private readonly INewGameService? newGames;

    public SystemCommands(
        IGame game,
        ScriptRunner scripts,
        Action? exitApplication = null,
        INewGameService? newGames = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
        this.exitApplication = exitApplication;
        this.newGames = newGames;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(
        Func<IReadOnlyList<TerminalEntry>> renderHelp) =>
    [
        new(
            "help",
            "  help                 Show this help",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.HostControls),
            (_, _) => Task.FromResult(renderHelp())),
        new(
            "exit",
            "  exit                 Close the game gracefully",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.HostControls),
            (arguments, _) => ExitAsync(arguments)),
        new(
            "status",
            "  status               Show player, location and operation summary",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.PlayerInspect),
            (_, cancellationToken) => StatusAsync(cancellationToken)),
        new(
            "reset",
            "  reset <mode> [--confirm]  Start a new Tutorial or Freeplay game",
            static () => true,
            ResetAsync,
            [
                new TerminalArgumentCompletion(new StaticCompletionProvider(["tutorial", "freeplay"])),
                new TerminalArgumentCompletion(
                    new StaticCompletionProvider(["--confirm"]),
                    static preceding => preceding.Count == 1)
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ResetAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count is < 2 or > 3 || !TryParseMode(arguments[1], out var mode))
            return [TerminalFormat.Error(ResetUsage)];

        if (arguments.Count == 2)
        {
            return
            [
                new TerminalEntry(
                    $"Starting a new {ModeDisplayName(mode)} game discards all unsaved progress, " +
                    "including permanent augmentations, programs, hardware, discoveries and home files. " +
                    "The autosave will be overwritten. " +
                    $"Run 'reset {ModeArgument(mode)} --confirm' to confirm.",
                    TerminalEntryKind.System)
            ];
        }

        if (!string.Equals(arguments[2], "--confirm", StringComparison.OrdinalIgnoreCase))
            return [TerminalFormat.Error(ResetUsage)];

        if (newGames is null)
            return [TerminalFormat.Error("Starting a new game is not configured.")];

        var result = await newGames.StartNewGameAsync(mode, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return
            [
                TerminalFormat.Error(
                    $"Unable to start a new {ModeDisplayName(mode)} game: {result.Message ?? "unknown error"}")
            ];
        }

        return [new($"Started a new {ModeDisplayName(mode)} game.", TerminalEntryKind.System)];
    }

    private static bool TryParseMode(string value, out ProgressionMode mode)
    {
        if (string.Equals(value, "tutorial", StringComparison.OrdinalIgnoreCase))
        {
            mode = ProgressionMode.Tutorial;
            return true;
        }
        if (string.Equals(value, "freeplay", StringComparison.OrdinalIgnoreCase))
        {
            mode = ProgressionMode.Freeplay;
            return true;
        }
        mode = default;
        return false;
    }

    private static string ModeArgument(ProgressionMode mode) =>
        mode == ProgressionMode.Freeplay ? "freeplay" : "tutorial";

    private static string ModeDisplayName(ProgressionMode mode) =>
        mode == ProgressionMode.Freeplay ? "Freeplay" : "Tutorial";

    public async Task<IReadOnlyList<TerminalEntry>> StatusAsync(CancellationToken cancellationToken)
    {
        var inspected = await game.SendAsync(
            new RecordStatusInspectedCommand(),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!inspected.IsSuccess)
            return [TerminalFormat.Error(inspected.Message ?? "Unable to inspect status.")];

        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken).ConfigureAwait(false);
        var operations = game.Current.Operations.Active;
        var entries = new List<TerminalEntry>
        {
            new($"Money: ${profile.Money.ToString("N2", CultureInfo.InvariantCulture)}", TerminalEntryKind.Output)
        };
        foreach (var skill in profile.Skills.IsDefaultOrEmpty
                     ? [new NullByte.Core.Gameplay.Skills.SkillQueryResult(
                         NullByte.Core.Gameplay.Skills.SkillIds.Hacking,
                         profile.HackingLevel,
                         profile.HackingExperience,
                         0d,
                         0d)]
                     : profile.Skills)
        {
            entries.Add(new(
                $"{NullByte.Core.Gameplay.Skills.SkillIds.GetDisplayName(skill.Id)}: level {skill.Level} ({skill.Experience.ToString("0.0", CultureInfo.InvariantCulture)} XP)",
                TerminalEntryKind.Output));
        }
        entries.Add(new($"Location: {TerminalFormat.Location(profile.CurrentServer, profile.CurrentDirectory)}", TerminalEntryKind.Output));
        entries.Add(new($"Discovered servers: {profile.DiscoveredServers.Length}", TerminalEntryKind.Output));
        entries.Add(new($"Active operations: {operations.Length}", TerminalEntryKind.Output));
        return entries;
    }

    private async Task<IReadOnlyList<TerminalEntry>> ExitAsync(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: exit")];

        await scripts.CancelAllAsync().ConfigureAwait(false);
        exitApplication?.Invoke();
        return [new("Shutting down.", TerminalEntryKind.System)];
    }
}
