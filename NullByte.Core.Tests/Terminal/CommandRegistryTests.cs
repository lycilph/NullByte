using NullByte.Core.Terminal;
using CommandContext = NullByte.Core.Terminal.CommandContext;
using TerminalCommand = NullByte.Core.Terminal.ICommand;

namespace NullByte.Core.Tests.Terminal;

public sealed class CommandRegistryTests
{
    [Fact]
    public void Register_CommandNameIsCaseInsensitive_ResolvesSameCommand()
    {
        var registry = new CommandRegistry();
        var command = new TestCommand("status");

        registry.Register(command);

        Assert.True(registry.TryGetCommand("STATUS", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_DuplicateCommandName_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(new TestCommand("status"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("STATUS")));

        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Register_MultiWordCommandName_NormalizesWhitespace()
    {
        var registry = new CommandRegistry();
        var command = new TestCommand("network scan");

        registry.Register(command);

        Assert.True(registry.TryGetCommand("  NETWORK   scan ", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_Alias_ResolvesToSameCommand()
    {
        var registry = new CommandRegistry();
        var command = new TestCommand("network scan", aliases: ["scan", "net scan"]);

        registry.Register(command);

        Assert.True(registry.TryGetCommand("NET   SCAN", out var resolved));
        Assert.Same(command, resolved);
    }

    [Fact]
    public void Register_AliasCollidingWithAnotherCommand_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(new TestCommand("network", aliases: ["net"]));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("scan", aliases: ["NET"])));

        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Register_AliasMatchingItsCanonicalName_Throws()
    {
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("status", aliases: ["STATUS"])));
    }

    [Fact]
    public void TryResolveCommand_MultipleMatchingPaths_UsesLongestMatch()
    {
        var registry = new CommandRegistry();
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
        var registry = new CommandRegistry();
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
        var registry = new CommandRegistry();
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
    public void SetAvailableCapabilityIds_LockedCommandsAreHiddenFromLookupAndCompletion()
    {
        var registry = new CommandRegistry();
        var publicCommand = new TestCommand("help");
        var lockedCommand = new TestCommand("nuke", requiredCapabilityId: "action.nuke");
        registry.Register(publicCommand);
        registry.Register(lockedCommand);

        registry.SetAvailableCapabilityIds([]);

        Assert.Equal(new[] { "help" }, registry.Commands.Select(command => command.Descriptor.Name));
        Assert.False(registry.TryGetCommand("nuke", out _));
        Assert.False(registry.TryResolveCommand(["nuke"], out _, out _));

        registry.SetAvailableCapabilityIds(["action.nuke"]);

        Assert.Equal(new[] { "help", "nuke" }, registry.Commands.Select(command => command.Descriptor.Name));
        Assert.True(registry.TryGetCommand("nuke", out var resolved));
        Assert.Same(lockedCommand, resolved);
    }

    [Fact]
    public void Register_CommandNameContainsOnlyWhitespace_Throws()
    {
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("   ")));
    }

    [Fact]
    public void Register_AfterRegistryIsSealed_Throws()
    {
        var registry = new CommandRegistry();
        registry.Seal();

        Assert.Throws<InvalidOperationException>(
            () => registry.Register(new TestCommand("status")));
    }

    [Fact]
    public void Commands_RegisteredInDifferentOrder_ReturnsCanonicalCommandsSorted()
    {
        var registry = new CommandRegistry();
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
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(
            () => registry.Register(new TestCommand("status", description: "")));
    }

    [Fact]
    public void Register_RequiredCapabilityIdIsWhitespace_Throws()
    {
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(() =>
            registry.Register(new TestCommand("nuke", requiredCapabilityId: " ")));
    }

    [Fact]
    public void SetAvailableCapabilityIds_WhitespaceIdentifier_Throws()
    {
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(() => registry.SetAvailableCapabilityIds([" "]));
    }

    [Fact]
    public void Register_InvalidArgumentMetadata_Throws()
    {
        var registry = new CommandRegistry();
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
        var registry = new CommandRegistry();
        var command = new TestCommand(
            "connect",
            arguments: [new("target host", "Target host", true)]);

        Assert.Throws<ArgumentException>(() => registry.Register(command));
    }

    private sealed class TestCommand(
        string name,
        string description = "A test command",
        IReadOnlyList<string>? aliases = null,
        IReadOnlyList<CommandArgumentDescriptor>? arguments = null,
        string? requiredCapabilityId = null) : TerminalCommand
    {
        public CommandDescriptor Descriptor { get; } =
            new(name, description, name, aliases, arguments, requiredCapabilityId);

        public TerminalResult Execute(
            CommandContext context,
            IReadOnlyList<string> arguments) =>
            TerminalResult.Continue();
    }
}
