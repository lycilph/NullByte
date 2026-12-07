using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandRegistryTests
{
    [Fact]
    public void Register_CommandNameIsCaseInsensitive_ResolvesSameCommand()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand("status");

        registry.Register(command);

        Assert.True(registry.TryGetCommand("STATUS", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_DuplicateCommandName_Throws()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("status"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("STATUS")));

        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Register_CommandNameContainsWhitespace_Throws()
    {
        var registry = new TerminalCommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("show status")));
    }

    [Fact]
    public void Register_AfterRegistryIsSealed_Throws()
    {
        var registry = new TerminalCommandRegistry();
        registry.Seal();

        Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("status")));
    }

    [Fact]
    public void Commands_RegisteredInDifferentOrder_ReturnsNameSortedCommands()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network"));
        registry.Register(new TestCommand("help"));
        registry.Register(new TestCommand("hack"));

        Assert.Equal(
            new[] { "hack", "help", "network" },
            registry.Commands.Select(command => command.Descriptor.Name));
    }

    [Fact]
    public void Register_MissingCommandMetadata_Throws()
    {
        var registry = new TerminalCommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("status", description: "")));
    }

    private sealed class TestCommand(
        string name,
        string description = "A test command") : ITerminalCommand
    {
        public TerminalCommandDescriptor Descriptor { get; } =
            new(name, description, name);

        public TerminalCommandResult Execute(
            TerminalCommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalCommandResult.Continue();
    }
}
