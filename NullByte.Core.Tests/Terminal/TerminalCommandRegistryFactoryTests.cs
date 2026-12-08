using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandRegistryFactoryTests
{
    [Fact]
    public void CreateDefault_RegistersExitCommandAndQuitAlias()
    {
        var registry = TerminalCommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.True(registry.TryGetCommand("exit", out var exitCommand));
        Assert.NotNull(exitCommand);
        Assert.Equal("exit", exitCommand.Descriptor.Name);

        Assert.True(registry.TryGetCommand("quit", out var quitCommand));
        Assert.Same(exitCommand, quitCommand);
    }

    [Fact]
    public void CreateDefault_RegistersNetworkingCommandsAndOmitsNetworkListingCommand()
    {
        var registry = TerminalCommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.True(registry.TryGetCommand("scan", out _));
        Assert.True(registry.TryGetCommand("analyze", out _));
        Assert.True(registry.TryGetCommand("connect", out _));
        Assert.True(registry.TryGetCommand("home", out _));
        Assert.False(registry.TryGetCommand("network", out _));
    }

    [Fact]
    public void CreateDefault_SealsRegistry()
    {
        var registry = TerminalCommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.Throws<InvalidOperationException>(
            () => registry.Register(new StubCommand()));
    }

    private sealed class StubApplicationLifetime : IApplicationLifetime
    {
        public void RequestShutdown()
        {
        }
    }

    private sealed class StubCommand : ITerminalCommand
    {
        public TerminalCommandDescriptor Descriptor { get; } =
            new("test", "Test command.", "test");

        public TerminalCommandResult Execute(
            TerminalCommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalCommandResult.Continue();
    }
}
