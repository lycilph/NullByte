using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Simulation;

namespace NullByte.Domain.Tests.Simulation;

public sealed class GameSimulationTests
{
    [Fact]
    public void Advance_NullGameState_ThrowsArgumentNullException()
    {
        var simulation = new GameSimulation();

        Assert.Throws<ArgumentNullException>(() => simulation.Advance(null!, TimeSpan.FromMilliseconds(50)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Advance_NonPositiveDuration_ThrowsArgumentOutOfRangeException(int milliseconds)
    {
        var simulation = new GameSimulation();
        var state = new GameState(new Player(1000m), new Network(), DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => simulation.Advance(state, TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Fact]
    public void Advance_ValidStateAndDuration_Completes()
    {
        var simulation = new GameSimulation();
        var state = new GameState(new Player(1000m), new Network(), DateTimeOffset.UnixEpoch);

        var facts = simulation.Advance(state, TimeSpan.FromMilliseconds(50));

        Assert.Empty(facts);
    }

    [Fact]
    public void Advance_LifetimeEarningsWouldOverflow_LeavesPlayerAndBotnetUnchanged()
    {
        const double initialTotalEarned = double.MaxValue - 1e299;
        var botnet = new Botnet();
        botnet.Restore([new BotnetNode()], initialTotalEarned);
        var state = new GameState(new Player(0m), new Network(), DateTimeOffset.UnixEpoch, botnet: botnet);
        var formulas = new BotnetFormulas(new BalanceConfig { BotnetProductionPerLevel = 1e300 });
        var simulation = new GameSimulation(formulas);

        Assert.Throws<OverflowException>(() => simulation.Advance(state, TimeSpan.FromSeconds(1)));

        Assert.Equal(0m, state.Player.Money);
        Assert.Equal(initialTotalEarned, state.Botnet.TotalEarned);
    }
}
