using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Player;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SystemCommands
{
    private readonly IGame game;
    private readonly ScriptRunner scripts;
    private readonly Action? exitApplication;

    public SystemCommands(IGame game, ScriptRunner scripts, Action? exitApplication = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
        this.exitApplication = exitApplication;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(
        Func<IReadOnlyList<TerminalEntry>> renderHelp) =>
    [
        new(
            "help",
            "  help                 Show this help",
            static () => true,
            (_, _) => Task.FromResult(renderHelp())),
        new(
            "exit",
            "  exit                 Close the game gracefully",
            static () => true,
            (arguments, _) => ExitAsync(arguments)),
        new(
            "status",
            "  status               Show player, location and operation summary",
            static () => true,
            (_, cancellationToken) => StatusAsync(cancellationToken))
    ];

    public async Task<IReadOnlyList<TerminalEntry>> StatusAsync(CancellationToken cancellationToken)
    {
        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken);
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
