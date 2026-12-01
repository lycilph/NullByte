using NullByte.ConsoleUI.Commands;
using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Programs;

namespace NullByte.ConsoleUI.Tests;

public sealed class CommandRegistrationTests
{
    [Theory]
    [InlineData("botnet")]
    [InlineData("cloud")]
    [InlineData("cloud buy")]
    [InlineData("cloud upgrade")]
    [InlineData("cloud rename")]
    [InlineData("run")]
    public void Player_commands_are_registered_and_are_not_debug_commands(string name)
    {
        var registry = ConsoleTestSetup.CreateRegistry();

        Assert.True(registry.TryGet(name, out var command));
        Assert.NotNull(command);
        Assert.False(command!.Debug);
    }

    [Fact]
    public void Run_documents_its_arguments()
    {
        var registry = ConsoleTestSetup.CreateRegistry();

        Assert.True(registry.TryGet("run", out var command));
        Assert.Equal("run <filename> [-t <threads>] [args...]", command!.Usage);
    }

    [Fact]
    public void Network_command_declares_its_global_hotkey()
    {
        var harness = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions { Money = 1_000 });
        Assert.True(harness.Session.Services.Programs.Purchase(ProgramCatalog.NetworkMapId).Succeeded);
        var registry = harness.Registry;

        Assert.True(registry.TryGet("network", out var command));
        Assert.NotNull(command!.Hotkey);
        Assert.Equal(ConsoleKey.M, command.Hotkey.Key);
        Assert.Equal(ConsoleModifiers.Control, command.Hotkey.Modifiers);
    }

    [Fact]
    public void Register_rejects_duplicate_hotkey_assignments()
    {
        var registry = new CommandRegistry();
        static CommandDefinition Definition(string name) =>
            new(name, name, name, _ => Task.CompletedTask)
            {
                Hotkey = new HotkeyBinding(ConsoleKey.M, ConsoleModifiers.Control)
            };

        registry.Register(Definition("first"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Register(Definition("second")));

        Assert.Contains("already assigned", exception.Message);
    }
}
