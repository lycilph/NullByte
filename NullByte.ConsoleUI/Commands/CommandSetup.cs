using NullByte.ConsoleUI.Commands.Groups;
using NullByte.ConsoleUI.Configuration;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.NetworkMap;
using NullByte.ConsoleUI.Dialogue;
using NullByte.Core.Services;
using NullByte.Editor;
using NullByte.Shell;
using NullByte.Shell.Persistence;

namespace NullByte.ConsoleUI.Commands;

public static class CommandSetup
{
    public static CommandRegistry Create(
        GameSession session,
        IGameTerminal terminal,
        HostRequestMailbox hostRequests,
        SaveManager? saves = null,
        IExternalEditorStatus? externalEditorStatus = null,
        AppSettings? settings = null)
    {
        var registry = new CommandRegistry(session.State.Narrative, session.Services.Programs);
        var workingDirectory = new WorkingDirectory(session.State);
        var formulas = session.Services.Formulas;
        var networkMap = new NetworkMapController(session.Services.Network, terminal);
        var dialogue = new DialogueController(session.Dialogue, terminal);
        var activityCommands = new ActivityCommands(session.Services.Activities, session.State.Player, formulas.Skills, terminal);

        List<ICommandGroup> groups =
        [
            new DebugCommands(session.State.Player, session.Clock, registry, terminal, externalEditorStatus),
            new SystemCommands(registry, terminal, hostRequests, settings, session.Narrative),
            new PlayerCommands(session.State.Player, session.Services.Network, formulas.Skills, terminal),
            new DarkWebCommands(session.Services.Programs, terminal),
            new NetworkCommands(session.Clock, session.Services.Network, formulas.Network, terminal, networkMap),
            new FileCommands(session.State.FileSystem, session.Services.Network, workingDirectory, session.Narrative, terminal),
            new ScriptCommands(session.Services.Network, session.Services.Scripts, workingDirectory, terminal),
            new ActionCommands(session.State.Player, session.Clock, formulas.ServerOperations, session.Services.Actions, session.Services.Network, terminal),
            new BotnetCommands(session.State.Botnet, session.Services.Botnet, formulas.Botnet, terminal),
            new CloudCommands(session.Services.CloudServers, terminal),
            activityCommands,
            new FactionCommands(session.Services.Factions, session.Services.Augmentations, activityCommands, terminal),
            new AugmentationCommands(
                session.Services.Augmentations,
                session.Services.Factions,
                session.Services.Prestige,
                session.Clock,
                hostRequests,
                terminal),
            new DialogueCommands(dialogue)
        ];

        // Hosts that cannot save (and tests) simply leave these out.
        if (saves is not null)
            groups.Add(new PersistenceCommands(session, saves, hostRequests, terminal));

        foreach (var group in groups)
            group.Register(registry);

        foreach (var command in registry.RegisteredCommands.Where(command => command.Hotkey is not null))
        {
            var binding = command.Hotkey!;
            terminal.RegisterGlobalHotkey(new Hotkey(
                binding.Key,
                () =>
                {
                    if (registry.TryGet(command.Name, out _))
                        terminal.QueueCommand(command.Name);
                },
                binding.Hint,
                binding.Modifiers));
        }

        return registry;
    }
}
