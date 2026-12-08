using TerminalCommand = NullByte.Core.Terminal.ICommand;
using CommandContext = NullByte.Core.Terminal.CommandContext;
using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class CommandRegistryFactoryTests
{
    [Fact]
    public void CreateDefault_RegistersExitCommandAndQuitAlias()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.True(registry.TryGetCommand("exit", out var exitCommand));
        Assert.NotNull(exitCommand);
        Assert.Equal("exit", exitCommand.Descriptor.Name);

        Assert.True(registry.TryGetCommand("quit", out var quitCommand));
        Assert.Same(exitCommand, quitCommand);
    }

    [Fact]
    public void CreateDefault_RegistersNetworkingCommandsAndOmitsNetworkListingCommand()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.True(registry.TryGetCommand("scan", out _));
        Assert.True(registry.TryGetCommand("analyze", out _));
        Assert.True(registry.TryGetCommand("connect", out _));
        Assert.True(registry.TryGetCommand("home", out _));
        Assert.False(registry.TryGetCommand("network", out _));
    }

    [Fact]
    public void CreateDefault_RegistersAllVirtualFileCommands()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        foreach (var name in new[] { "ls", "cd", "pwd", "cat", "mkdir", "rmdir", "rm", "mv", "scp" })
            Assert.True(registry.TryGetCommand(name, out _), $"Expected command '{name}' to be registered.");
        Assert.False(registry.TryGetCommand("edit", out _));
    }

    [Fact]
    public void CreateDefault_SealsRegistry()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.Throws<InvalidOperationException>(
            () => registry.Register(new StubCommand()));
    }

    private sealed class StubApplicationLifetime : IApplicationLifetime
    {
        public void RequestShutdown()
        {
        }
    }

    private sealed class StubCommand : TerminalCommand
    {
        public CommandDescriptor Descriptor { get; } =
            new("test", "Test command.", "test");

        public TerminalResult Execute(
            CommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalResult.Continue();
    }
}
