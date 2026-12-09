using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Simulation;

namespace NullByte.Domain.Tests.Simulation;

public sealed class BotnetSimulationTests
{
    [Fact]
    public void Advance_WithOneNode_AddsPassiveIncomeAndLifetimeEarnings()
    {
        var state = new GameState(new Player(0), new Network(), DateTimeOffset.UnixEpoch);
        state.Botnet.AddNode();
        var simulation = new GameSimulation(new BotnetFormulas(new BalanceConfig()));

        var facts = simulation.Advance(state, TimeSpan.FromSeconds(2));

        Assert.Empty(facts);
        Assert.Equal(3m, state.Player.Money);
        Assert.Equal(3d, state.Botnet.TotalEarned);
    }

    [Fact]
    public void Advance_WithoutNodes_DoesNotChangePlayerMoney()
    {
        var state = new GameState(new Player(10), new Network(), DateTimeOffset.UnixEpoch);
        var simulation = new GameSimulation();

        simulation.Advance(state, TimeSpan.FromSeconds(5));

        Assert.Equal(10m, state.Player.Money);
        Assert.Equal(0d, state.Botnet.TotalEarned);
    }
}
