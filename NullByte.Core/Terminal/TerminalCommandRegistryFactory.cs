namespace NullByte.Core.Terminal;

/// <summary>
/// Creates the built-in terminal command registry.
/// </summary>
public static class TerminalCommandRegistryFactory
{
    public static TerminalCommandRegistry CreateDefault()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new HelpTerminalCommand(registry));
        registry.Register(new ClearTerminalCommand());
        registry.Register(new StatusTerminalCommand());
        registry.Register(new NetworkTerminalCommand());
        registry.Register(new HackTerminalCommand());
        registry.Register(new CancelTerminalCommand());
        registry.Register(new MultiWordTestTerminalCommand());
        registry.Seal();
        return registry;
    }
}
