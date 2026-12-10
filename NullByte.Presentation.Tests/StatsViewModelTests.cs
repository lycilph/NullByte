using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class StatsViewModelTests
{
    [Fact]
    public async Task Construct_GameSnapshot_ProjectsAllSixSkillLevels()
    {
        var network = new Network();
        var home = new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(home);
        var player = new Player(0, home.Id);
        player.Skills.AddExperience(SkillKind.Hacking, 10_000);
        player.Skills.AddExperience(SkillKind.Strength, 2_000);
        var balance = new BalanceConfig
        {
            HackingSkillMultiplier = 2,
            StrengthSkillMultiplier = 0.5
        };
        var formulas = new SkillFormulas(balance);
        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            skillFormulas: formulas, activityCatalog: ActivityCatalog.Empty);
        using var viewModel = new StatsViewModel(game, new TerminalSession(new StubDispatcher()));

        Assert.Equal(6, viewModel.Skills.Count);
        Assert.Equal(formulas.CalculateLevel(SkillKind.Hacking, 10_000), viewModel.Skills.Single(skill => skill.Name == "Hacking").Level);
        Assert.Equal(formulas.CalculateLevel(SkillKind.Strength, 2_000), viewModel.Skills.Single(skill => skill.Name == "Strength").Level);
        Assert.Equal(
            ["Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"],
            viewModel.Skills.Select(skill => skill.Name));
    }

    private sealed class StubDispatcher : ICommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation => null;

        public event Action<TerminalOperationProgress?>? OperationProgressChanged
        {
            add { }
            remove { }
        }

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) => Task.FromResult(new CompletionResult(0, 0, []));

        public TerminalResult Dispatch(string command) => TerminalResult.Continue();
    }
}
