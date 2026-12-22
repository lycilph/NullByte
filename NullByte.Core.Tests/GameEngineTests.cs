using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class GameEngineTests
{
    private static readonly GameLoopOptions TestOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 4,
        MaxBatchSize = 8
    };

    [Fact]
    public void ExecuteCommand_EarnMoney_MutatesStateAndEmitsSequencedEventAtCommit()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var result = engine.ExecuteCommand(new EarnMoneyCommand(25m, "test"), Actor.System);

        Assert.True(result.IsSuccess);
        Assert.Equal(25m, result.Value);
        Assert.Equal(0m, engine.Current.Player.Money);

        var publication = engine.Commit();

        Assert.Equal(25m, publication.View.Player.Money);
        var earned = Assert.IsType<MoneyEarned>(Assert.Single(publication.Events));
        Assert.Equal(1, earned.Sequence);
        Assert.Equal(25m, earned.Amount);
        Assert.Equal(25m, earned.Balance);
        Assert.Equal("test", earned.Reason);
        Assert.Equal(Actor.System, earned.Actor);
    }

    [Fact]
    public void ExecuteCommand_InvalidAmount_IsRejectedWithoutMutationOrEvent()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var result = engine.ExecuteCommand(new EarnMoneyCommand(0m), Actor.System);

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid-amount", result.RejectionCode);
        Assert.NotNull(result.Message);

        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(0m, publication.View.Player.Money);
    }

    [Fact]
    public void ExecuteCommand_EarnMoneyOverflow_IsRejectedWithoutMutationOrEvent()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);
        engine.ExecuteCommand(new EarnMoneyCommand(decimal.MaxValue - 10m), Actor.System);
        engine.Commit();

        var result = engine.ExecuteCommand(new EarnMoneyCommand(11m), Actor.System);

        Assert.False(result.IsSuccess);
        Assert.Equal("money-overflow", result.RejectionCode);
        Assert.NotNull(result.Message);

        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(decimal.MaxValue - 10m, publication.View.Player.Money);
    }

    [Fact]
    public void ExecuteQuery_GetMoney_ReturnsCurrentBalance()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);
        engine.ExecuteCommand(new EarnMoneyCommand(12.5m), Actor.System);

        var balance = engine.ExecuteQuery(new GetMoneyQuery());

        Assert.Equal(12.5m, balance);
    }

    [Fact]
    public void Commit_MultipleEvents_NumbersThemInEmissionOrder()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);
        engine.ExecuteCommand(new EarnMoneyCommand(10m, "first"), Actor.Ui);
        engine.Commit();
        engine.ExecuteCommand(new EarnMoneyCommand(5m, "second"), Actor.Ui);

        var publication = engine.Commit();

        var earned = Assert.IsType<MoneyEarned>(Assert.Single(publication.Events));
        Assert.Equal(2, earned.Sequence);
        Assert.Equal(15m, earned.Balance);
    }

    [Fact]
    public void Advance_ElapsedBelowFixedStep_AccumulatesWithoutAdvancingClock()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var steps = engine.Advance(TimeSpan.FromMilliseconds(49));

        Assert.Equal(0, steps);
        Assert.Equal(TimeSpan.Zero, engine.Clock.Elapsed);
    }

    [Fact]
    public void Advance_AccumulatedElapsed_RunsWholeFixedSteps()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        Assert.Equal(0, engine.Advance(TimeSpan.FromMilliseconds(30)));
        Assert.Equal(1, engine.Advance(TimeSpan.FromMilliseconds(20)));
        Assert.Equal(TimeSpan.FromMilliseconds(50), engine.Clock.Elapsed);

        Assert.Equal(2, engine.Advance(TimeSpan.FromMilliseconds(120)));
        Assert.Equal(TimeSpan.FromMilliseconds(150), engine.Clock.Elapsed);
    }

    [Fact]
    public void Advance_LargeElapsed_IsBoundedByMaxStepsAndAccumulatedTime()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var steps = engine.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(4, steps);
        Assert.Equal(TimeSpan.FromMilliseconds(200), engine.Clock.Elapsed);

        Assert.Equal(0, engine.Advance(TimeSpan.FromMilliseconds(49)));
        Assert.Equal(1, engine.Advance(TimeSpan.FromMilliseconds(1)));
        Assert.Equal(TimeSpan.FromMilliseconds(250), engine.Clock.Elapsed);
    }
}
