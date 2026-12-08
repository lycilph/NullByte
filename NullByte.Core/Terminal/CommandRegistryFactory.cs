using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal.Commands;

namespace NullByte.Core.Terminal;

/// <summary>
/// Creates the built-in terminal command registry.
/// </summary>
public static class CommandRegistryFactory
{
    public static CommandRegistry CreateDefault(IApplicationLifetime applicationLifetime)
    {
        var registry = new CommandRegistry();
        registry.Register(new Help(registry));
        registry.Register(new Exit(applicationLifetime));
        registry.Register(new Clear());
        registry.Register(new Status());
        registry.Register(new Scan());
        registry.Register(new Analyze());
        registry.Register(new Connect());
        registry.Register(new Home());
        registry.Register(new Hack());
        registry.Register(new Cancel());
        registry.Seal();
        return registry;
    }
}
