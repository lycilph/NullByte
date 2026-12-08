using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal.Commands;

namespace NullByte.Core.Terminal;

/// <summary>
/// Creates the built-in terminal command registry.
/// </summary>
public static class TerminalCommandRegistryFactory
{
    public static TerminalCommandRegistry CreateDefault(IApplicationLifetime applicationLifetime)
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new HelpTerminalCommand(registry));
        registry.Register(new ExitTerminalCommand(applicationLifetime));
        registry.Register(new ClearTerminalCommand());
        registry.Register(new StatusTerminalCommand());
        registry.Register(new ScanTerminalCommand());
        registry.Register(new AnalyzeTerminalCommand());
        registry.Register(new ConnectTerminalCommand());
        registry.Register(new HomeTerminalCommand());
        registry.Register(new HackTerminalCommand());
        registry.Register(new CancelTerminalCommand());
        registry.Seal();
        return registry;
    }
}
