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
        Assert.False(registry.TryGetCommand("cancel", out _));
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

        Assert.False(registry.TryGetCommand("cancel", out _));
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

    [Fact]
    public void CreateDefault_AssignsLegacyProgressionRequirementsToAllCommandGroups()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["help"] = "host.controls",
            ["exit"] = "host.controls",
            ["clear"] = "host.controls",
            ["status"] = "player.inspect",
            ["scan"] = "network.scan",
            ["analyze"] = "network.analyze",
            ["connect"] = "network.connect",
            ["home"] = "network.connect",
            ["nuke"] = "server.root-access",
            ["brutessh"] = "server.root-access",
            ["ftpcrack"] = "server.root-access",
            ["relaysmtp"] = "server.root-access",
            ["httpworm"] = "server.root-access",
            ["sqlinject"] = "server.root-access",
            ["hack"] = "server.operations",
            ["grow"] = "server.operations",
            ["weaken"] = "server.operations",
            ["backdoor"] = "server.backdoor",
            ["ls"] = "files.navigation",
            ["cd"] = "files.navigation",
            ["pwd"] = "files.navigation",
            ["cat"] = "files.read",
            ["mkdir"] = "files.manage",
            ["rmdir"] = "files.manage",
            ["rm"] = "files.manage",
            ["mv"] = "files.manage",
            ["copy"] = "files.manage",
            ["scp"] = "files.manage",
            ["edit"] = "files.manage",
            ["run"] = "scripts.execute",
            ["mem"] = "scripts.inspect",
            ["free"] = "scripts.inspect",
            ["ps"] = "scripts.inspect",
            ["kill"] = "scripts.control",
            ["killall"] = "scripts.control"
        };

        foreach (var (name, capability) in expected)
            Assert.Equal(capability, GetRequiredCapability(registry, name));

        Assert.All(registry.Commands, command =>
            Assert.False(string.IsNullOrWhiteSpace(command.Descriptor.RequiredCapabilityId),
                $"Command '{command.Descriptor.Name}' must be progression-gated."));
    }

    [Fact]
    public void CreateDefault_OnlyExposesStatusBeforeTheFirstStatusInspection()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());
        registry.SetAvailableCapabilityIds(["player.inspect"]);

        var command = Assert.Single(registry.Commands);
        Assert.Equal("status", command.Descriptor.Name);
        Assert.True(registry.TryGetCommand("status", out _));
        Assert.False(registry.TryGetCommand("help", out _));
        Assert.False(registry.TryGetCommand("scan", out _));
    }

    [Fact]
    public void CreateDefault_ExposesCommandsAtEachLegacyProgressionStep()
    {
        var registry = CommandRegistryFactory.CreateDefault(new StubApplicationLifetime());

        registry.SetAvailableCapabilityIds(["player.inspect", "host.controls", "network.scan", "player.profile"]);
        Assert.True(registry.TryGetCommand("help", out _));
        Assert.True(registry.TryGetCommand("scan", out _));
        Assert.False(registry.TryGetCommand("analyze", out _));

        registry.SetAvailableCapabilityIds(["network.analyze"]);
        Assert.True(registry.TryGetCommand("analyze", out _));
        Assert.False(registry.TryGetCommand("connect", out _));

        registry.SetAvailableCapabilityIds(["network.connect"]);
        Assert.True(registry.TryGetCommand("connect", out _));
        Assert.True(registry.TryGetCommand("home", out _));
        Assert.False(registry.TryGetCommand("nuke", out _));

        registry.SetAvailableCapabilityIds(["server.root-access"]);
        foreach (var name in new[] { "nuke", "brutessh", "ftpcrack", "relaysmtp", "httpworm", "sqlinject" })
            Assert.True(registry.TryGetCommand(name, out _));
        Assert.False(registry.TryGetCommand("hack", out _));

        registry.SetAvailableCapabilityIds(["server.operations", "server.backdoor", "host.controls"]);
        foreach (var name in new[] { "hack", "grow", "weaken", "backdoor" })
            Assert.True(registry.TryGetCommand(name, out _));
        Assert.False(registry.TryGetCommand("ls", out _));

        registry.SetAvailableCapabilityIds(["files.navigation", "files.read", "files.manage"]);
        foreach (var name in new[] { "ls", "cd", "pwd", "cat", "mkdir", "rmdir", "rm", "mv", "copy", "scp", "edit" })
            Assert.True(registry.TryGetCommand(name, out _));
        Assert.False(registry.TryGetCommand("run", out _));

        registry.SetAvailableCapabilityIds(["scripts.execute"]);
        Assert.True(registry.TryGetCommand("run", out _));
        Assert.False(registry.TryGetCommand("ps", out _));

        registry.SetAvailableCapabilityIds(["scripts.inspect", "scripts.control"]);
        foreach (var name in new[] { "mem", "free", "ps", "kill", "killall" })
            Assert.True(registry.TryGetCommand(name, out _));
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
