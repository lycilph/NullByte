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
    public void Register_MultiWordCommandName_NormalizesWhitespace()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand("network scan");

        registry.Register(command);

        Assert.True(registry.TryGetCommand("  NETWORK   scan ", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_Alias_ResolvesToSameCommand()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand("network scan", aliases: ["scan", "net scan"]);

        registry.Register(command);

        Assert.True(registry.TryGetCommand("NET   SCAN", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_AliasCollidingWithAnotherCommand_Throws()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network", aliases: ["net"]));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("scan", aliases: ["NET"])));

        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Register_AliasMatchingItsCanonicalName_Throws()
    {
        var registry = new TerminalCommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("status", aliases: ["STATUS"])));
    }

    [Fact]
    public void TryResolveCommand_MultipleMatchingPaths_UsesLongestMatch()
    {
        var registry = new TerminalCommandRegistry();
        var network = new TestCommand("network");
        var scan = new TestCommand("network scan");
        registry.Register(network);
        registry.Register(scan);

        var found = registry.TryResolveCommand(
            ["network", "scan", "remote"],
            out var resolved,
            out var consumedTokenCount);

        Assert.True(found);
        Assert.Same(scan, resolved);
        Assert.Equal(2, consumedTokenCount);
    }

    [Fact]
    public void TryResolveCommand_AliasPath_ResolvesAndReportsConsumedTokens()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand("network scan", aliases: ["net scan"]);
        registry.Register(command);

        var found = registry.TryResolveCommand(
            ["NET", "SCAN", "remote"],
            out var resolved,
            out var consumedTokenCount);

        Assert.True(found);
        Assert.Same(command, resolved);
        Assert.Equal(2, consumedTokenCount);
    }

    [Fact]
    public void TryResolveCommand_NoMatch_ReturnsFalseAndZeroConsumedTokens()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network scan"));

        var found = registry.TryResolveCommand(
            ["network", "status"],
            out var resolved,
            out var consumedTokenCount);

        Assert.False(found);
        Assert.Null(resolved);
        Assert.Equal(0, consumedTokenCount);
    }

    [Fact]
    public void Register_CommandNameContainsOnlyWhitespace_Throws()
    {
        var registry = new TerminalCommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("   ")));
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
    public void Commands_RegisteredInDifferentOrder_ReturnsCanonicalCommandsSorted()
    {
        var registry = new TerminalCommandRegistry();
        registry.Register(new TestCommand("network", aliases: ["net"]));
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

    [Fact]
    public void Register_InvalidArgumentMetadata_Throws()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand(
            "connect",
            arguments:
            [
                new("host", "Target host", true),
                new("HOST", "Duplicate target host", false)
            ]);

        Assert.Throws<ArgumentException>(() => registry.Register(command));
    }

    [Fact]
    public void Register_ArgumentNameContainsWhitespace_Throws()
    {
        var registry = new TerminalCommandRegistry();
        var command = new TestCommand(
            "connect",
            arguments: [new("target host", "Target host", true)]);

        Assert.Throws<ArgumentException>(() => registry.Register(command));
    }

    private sealed class TestCommand(
        string name,
        string description = "A test command",
        IReadOnlyList<string>? aliases = null,
        IReadOnlyList<TerminalCommandArgumentDescriptor>? arguments = null) : ITerminalCommand
    {
        public TerminalCommandDescriptor Descriptor { get; } =
            new(name, description, name, aliases, arguments);

        public TerminalCommandResult Execute(
            TerminalCommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalCommandResult.Continue();
    }
}
