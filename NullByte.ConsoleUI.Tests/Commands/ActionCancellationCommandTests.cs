using NullByte.ConsoleUI.Commands;
using NullByte.ConsoleUI.Commands.Groups;
using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Formulas;
using NullByte.Core.Randomness;
using NullByte.Core.Services;
using NullByte.Core.Time;

namespace NullByte.ConsoleUI.Tests.Commands;

public sealed class ActionCancellationCommandTests
{
    [Theory]
    [InlineData("hack")]
    [InlineData("grow")]
    [InlineData("weaken")]
    [InlineData("backdoor")]
    public async Task CtrlC_CancelsManualActionWithoutApplyingEffects(string command)
    {
        var server = new Server(
            "home",
            maximumMoney: 100_000,
            startingMoney: 50_000,
            baseDifficulty: 5,
            minimumSecurity: 1,
            startingSecurity: 5,
            requiredHackingLevel: 1,
            growthParameter: 20,
            maximumRam: 8,
            hasRootAccess: true);
        var state = new GameState(new Player(server.Id, startingMoney: 1_000), TestGameFactory.CreateNetwork(server));
        var clock = new FakeGameClock();
        var scheduler = new GameScheduler(clock);
        var formulas = new FormulaSet(new BalanceConfig());
        var actions = new ServerActions(
            state,
            scheduler,
            formulas.ServerOperations,
            formulas.Skills,
            new SeededRandomSource(1));
        var network = new NetworkService(state, scheduler, formulas.Network);
        var terminal = new FakeTerminal();

        var registry = new CommandRegistry();
        new ActionCommands(state.Player, clock, formulas.ServerOperations, actions, network, terminal).Register(registry);
        var dispatcher = new CommandDispatcher(registry, terminal);

        var initialPlayerMoney = state.Player.Money;
        var initialServerMoney = server.Money;
        var initialSecurity = server.Security;
        var initialExperience = state.Player.Skills.GetExperience(SkillKind.Hacking);

        var running = dispatcher.DispatchAsync(command);

        Assert.False(running.IsCompleted);
        Assert.NotNull(terminal.Panel);
        Assert.Contains(
            terminal.Panel!.Hotkeys,
            hotkey => hotkey.Key == ConsoleKey.C && hotkey.Modifiers == ConsoleModifiers.Control);

        Assert.True(terminal.Press(ConsoleKey.C, ConsoleModifiers.Control));
        await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Null(terminal.Panel);
        Assert.Contains("Action canceled.", terminal.Text);
        Assert.Equal(initialPlayerMoney, state.Player.Money);
        Assert.Equal(initialServerMoney, server.Money);
        Assert.Equal(initialSecurity, server.Security);
        Assert.Equal(initialExperience, state.Player.Skills.GetExperience(SkillKind.Hacking));
        Assert.False(server.HasBackdoor);

        // The command dispatcher is free to process another command after cancellation.
        Assert.True(await dispatcher.DispatchAsync("nuke"));
    }
}
