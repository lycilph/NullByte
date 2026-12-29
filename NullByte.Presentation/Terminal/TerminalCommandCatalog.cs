using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal.Commands;
using NullByte.Scripting;
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalCommandCatalog
{
    private readonly IReadOnlyList<TerminalCommandDescriptor> commands;

    public TerminalCommandCatalog(IEnumerable<TerminalCommandDescriptor> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        this.commands = commands.ToArray();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var command in this.commands)
        {
            if (!seen.Add(command.Name))
                throw new ArgumentException($"Duplicate terminal command '{command.Name}'.", nameof(commands));
        }
    }

    public IReadOnlyList<TerminalCommandDescriptor> Commands => commands;

    public TerminalCommandDescriptor? Find(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        return commands.FirstOrDefault(command =>
            string.Equals(command.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public TerminalCommandDescriptor? FindAvailable(string? name)
    {
        var descriptor = Find(name);
        return descriptor is not null && descriptor.IsAvailable() ? descriptor : null;
    }

    public IReadOnlyList<string> GetCompletionCommandNames() =>
        TerminalCandidates.Normalize(
            commands
                .Where(command => command.IsCompletionAvailable())
                .Select(command => command.Name));

    public IReadOnlyList<TerminalEntry> RenderHelp()
    {
        var entries = new List<TerminalEntry>
        {
            new("Available commands:", TerminalEntryKind.System)
        };
        var renderedLines = new HashSet<string>(StringComparer.Ordinal);
        var orderedCommands = commands
            .OrderBy(command => command.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var command in orderedCommands)
        {
            if (!command.IsAvailable() || !renderedLines.Add(command.HelpLine))
                continue;

            entries.Add(new(command.HelpLine, TerminalEntryKind.Output));
        }

        return entries;
    }

    public static TerminalCommandCatalog Create(
        IGame game,
        ScriptRuntime scripts,
        ISaveGameService? saveService = null,
        Action? exitApplication = null,
        IInterfaceSelection? interfaceSelection = null,
        INewGameService? newGames = null,
        Action<string>? editRequested = null,
        Action? clearRequested = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);

        var system = new SystemCommands(game, scripts, exitApplication, newGames, clearRequested);
        var network = new NetworkCommands(game);
        var hacking = new HackingCommands(game);
        var programs = new ProgramCommands(game);
        var activities = new ActivityCommands(game);
        var files = new FileCommands(game, interfaceSelection, editRequested);
        var script = new ScriptCommands(game, scripts);
        var narrative = new NarrativeCommands(game);
        var factions = new FactionCommands(game);
        var augmentations = new AugmentationCommands(game, scripts);
        var hardware = new HardwareCommands(game);
        var botnet = new BotnetCommands(game);
        var cloud = new CloudCommands(game);
        var interfaces = new InterfaceCommands(game, interfaceSelection);
        var simulation = new SimulationCommands(game);
        var components = new TerminalCompletionComponents();

        TerminalCommandCatalog catalog = null!;
        var descriptors = new List<TerminalCommandDescriptor>();
        descriptors.AddRange(system.CreateDescriptors(() => catalog.RenderHelp()));
        descriptors.AddRange(network.CreateDescriptors(components));
        descriptors.AddRange(hacking.CreateDescriptors(components));
        descriptors.AddRange(programs.CreateDescriptors(components));
        descriptors.AddRange(activities.CreateDescriptors(components));
        descriptors.AddRange(files.CreateDescriptors(components));
        descriptors.AddRange(script.CreateDescriptors(components));
        descriptors.AddRange(narrative.CreateDescriptors());
        descriptors.AddRange(factions.CreateDescriptors(components));
        descriptors.AddRange(augmentations.CreateDescriptors(components));
        descriptors.AddRange(hardware.CreateDescriptors(components));
        descriptors.AddRange(botnet.CreateDescriptors());
        descriptors.AddRange(cloud.CreateDescriptors(components));
        descriptors.AddRange(interfaces.CreateDescriptors(components));
        descriptors.AddRange(SaveCommands.CreateDescriptors(game, game as IGameSession, saveService, scripts, components));
        descriptors.AddRange(simulation.CreateDescriptors());
        catalog = new TerminalCommandCatalog(descriptors);
        return catalog;
    }
}
