using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal;
using CommandContext = NullByte.Core.Terminal.CommandContext;
using TerminalCommand = NullByte.Core.Terminal.ICommand;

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
    public void CreateDefault_RegistersCopyCommandAndCpAlias()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.True(registry.TryGetCommand("copy", out var copyCommand));
        Assert.NotNull(copyCommand);
        Assert.Equal("copy", copyCommand.Descriptor.Name);
        Assert.Equal(["cp"], copyCommand.Descriptor.Aliases);

        Assert.True(registry.TryGetCommand("cp", out var cpCommand));
        Assert.Same(copyCommand, cpCommand);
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
    public void CreateDefault_RegistersFileAndEditorCommands()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        foreach (var name in new[] { "ls", "cd", "pwd", "cat", "mkdir", "rmdir", "rm", "mv", "copy", "scp", "edit" })
            Assert.True(registry.TryGetCommand(name, out _), $"Expected command '{name}' to be registered.");
    }

    [Fact]
    public void CreateDefault_RegistersAllTimedServerActionCommands()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        foreach (var name in new[] { "hack", "grow", "weaken", "backdoor" })
            Assert.True(registry.TryGetCommand(name, out _), $"Expected command '{name}' to be registered.");
    }

    [Fact]
    public void CreateDefault_SealsRegistry()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.Throws<InvalidOperationException>(
            () => registry.Register(new StubCommand()));
    }


    [Fact]
    public void CreateDefault_AssignsLegacyProgressionRequirementsToNetworkAndServerCommands()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        Assert.Equal("network.analyze", GetRequiredCapability(registry, "analyze"));
        Assert.Equal("network.connect", GetRequiredCapability(registry, "connect"));
        Assert.Equal("network.connect", GetRequiredCapability(registry, "home"));

        foreach (var name in new[] { "hack", "grow", "weaken" })
            Assert.Equal("server.operations", GetRequiredCapability(registry, name));

        Assert.Equal("server.backdoor", GetRequiredCapability(registry, "backdoor"));
    }

    [Fact]
    public void CreateDefault_ProgressionRequirementsFilterCommandsFromLookupAndHelp()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        registry.SetAvailableCapabilityIds([]);

        Assert.False(registry.TryGetCommand("analyze", out _));
        Assert.False(registry.TryGetCommand("hack", out _));
        Assert.DoesNotContain(registry.Commands, command => command.Descriptor.Name is "analyze" or "hack");

        registry.SetAvailableCapabilityIds(["network.analyze"]);

        Assert.True(registry.TryGetCommand("analyze", out _));
        Assert.False(registry.TryGetCommand("hack", out _));

        registry.SetAvailableCapabilityIds(["server.operations"]);

        Assert.False(registry.TryGetCommand("analyze", out _));
        Assert.True(registry.TryGetCommand("hack", out _));
    }

    private static string? GetRequiredCapability(CommandRegistry registry, string name)
    {
        Assert.True(registry.TryGetCommand(name, out var command));
        return command!.Descriptor.RequiredCapabilityId;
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
