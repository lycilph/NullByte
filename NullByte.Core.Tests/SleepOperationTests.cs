using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class SleepOperationTests
{
    [Fact]
    public void SleepCommand_ValidDuration_StartsTimedOperationAndCompletesOnGameTime()
    {
        var engine = TestGame.CreateEngine();
        var actor = Actor.Script("process-1");

        var started = TestGame.ExecuteSuccess(
            engine,
            new SleepCommand(TimeSpan.FromMilliseconds(150)),
            actor);
        var startPublication = engine.Commit();
        var operation = Assert.Single(startPublication.View.Operations.Active);

        Assert.Equal(started.OperationId, operation.Id);
        Assert.Equal(TimeSpan.FromMilliseconds(150), started.Duration);
        Assert.Equal("sleep", operation.Type);
        Assert.Equal("game time", operation.TargetHostname);
        Assert.Equal(1, operation.Threads);
        Assert.Equal(actor, operation.Owner);
        Assert.Equal(TimeSpan.FromMilliseconds(150), operation.Duration);
        Assert.Equal(TimeSpan.Zero, operation.Elapsed);
        Assert.Empty(startPublication.Events);

        TestGame.RunSteps(engine, 2);
        var halfway = engine.Commit();
        var inProgress = Assert.Single(halfway.View.Operations.Active);
        Assert.Equal(TimeSpan.FromMilliseconds(100), inProgress.Elapsed);
        Assert.Empty(halfway.Events);

        TestGame.RunSteps(engine, 1);
        var completed = engine.Commit();
        Assert.Empty(completed.View.Operations.Active);
        var sleepCompleted = Assert.IsType<SleepCompleted>(Assert.Single(completed.Events));
        Assert.Equal(started.OperationId, sleepCompleted.OperationId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SleepCommand_NonPositiveDuration_IsRejectedWithoutOperation(int milliseconds)
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(
            new SleepCommand(TimeSpan.FromMilliseconds(milliseconds)),
            Actor.Script("process-1"));
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid-duration", result.RejectionCode);
        Assert.Empty(publication.View.Operations.Active);
        Assert.Empty(publication.Events);
    }

    [Fact]
    public void SleepOperation_WhilePaused_DoesNotAdvanceUntilResumed()
    {
        var engine = TestGame.CreateEngine();
        TestGame.ExecuteSuccess(engine, new SleepCommand(TimeSpan.FromMilliseconds(100)), Actor.Script("s1"));
        TestGame.ExecuteSuccess(engine, new SetPausedCommand(true), Actor.Terminal);
        engine.Commit();

        Assert.Equal(0, engine.Advance(TimeSpan.FromSeconds(5)));
        var paused = engine.Commit();
        var active = Assert.Single(paused.View.Operations.Active);
        Assert.Equal(TimeSpan.Zero, active.Elapsed);
        Assert.Empty(paused.Events);

        TestGame.ExecuteSuccess(engine, new SetPausedCommand(false), Actor.Terminal);
        TestGame.RunSteps(engine, 1);
        var resumed = engine.Commit();
        Assert.Equal(TimeSpan.FromMilliseconds(50), Assert.Single(resumed.View.Operations.Active).Elapsed);

        TestGame.RunSteps(engine, 1);
        var completed = engine.Commit();
        Assert.IsType<SleepCompleted>(Assert.Single(completed.Events));
        Assert.Empty(completed.View.Operations.Active);
    }

    [Fact]
    public void SleepOperation_WithSpeedMultiplier_AdvancesUsingScaledGameTime()
    {
        var engine = TestGame.CreateEngine();
        var started = TestGame.ExecuteSuccess(
            engine,
            new SleepCommand(TimeSpan.FromMilliseconds(100)),
            Actor.Script("s1"));
        TestGame.ExecuteSuccess(engine, new SetSimulationSpeedCommand(2), Actor.Terminal);
        engine.Commit();

        var steps = engine.Advance(TimeSpan.FromMilliseconds(50));
        var publication = engine.Commit();

        Assert.Equal(2, steps);
        Assert.Empty(publication.View.Operations.Active);
        var completed = Assert.IsType<SleepCompleted>(Assert.Single(publication.Events));
        Assert.Equal(started.OperationId, completed.OperationId);
    }

    [Fact]
    public void SleepOperation_CancelOwnedOperations_CancelsMatchingOwnerAndPreventsCompletion()
    {
        var owner = Actor.Script("process-1");
        var other = Actor.Script("process-2");
        var engine = TestGame.CreateEngine();
        var started = TestGame.ExecuteSuccess(engine, new SleepCommand(TimeSpan.FromMilliseconds(100)), owner);
        TestGame.ExecuteSuccess(engine, new SleepCommand(TimeSpan.FromMilliseconds(100)), other);
        engine.Commit();

        var canceled = TestGame.ExecuteSuccess(engine, new CancelOwnedOperationsCommand(), owner);
        var canceledPublication = engine.Commit();

        Assert.Equal(1, canceled);
        var remaining = Assert.Single(canceledPublication.View.Operations.Active);
        Assert.Equal(other, remaining.Owner);
        var canceledEvent = Assert.IsType<OperationCanceled>(Assert.Single(canceledPublication.Events));
        Assert.Equal(started.OperationId, canceledEvent.OperationId);
        Assert.Equal("sleep", canceledEvent.Type);
        Assert.Equal("game time", canceledEvent.TargetHostname);
        Assert.Equal(owner, canceledEvent.Owner);

        TestGame.RunSteps(engine, 2);
        var completed = engine.Commit();
        var otherCompleted = Assert.IsType<SleepCompleted>(Assert.Single(completed.Events));
        Assert.NotEqual(started.OperationId, otherCompleted.OperationId);
        Assert.Empty(completed.View.Operations.Active);
    }

    [Fact]
    public void SleepOperation_CancelOperation_RequiresOwnerAndStopsCompletion()
    {
        var owner = Actor.Script("process-1");
        var engine = TestGame.CreateEngine();
        var started = TestGame.ExecuteSuccess(engine, new SleepCommand(TimeSpan.FromMilliseconds(100)), owner);
        engine.Commit();

        var rejected = engine.ExecuteCommand(new CancelOperationCommand(started.OperationId), Actor.Terminal);
        var canceled = engine.ExecuteCommand(new CancelOperationCommand(started.OperationId), owner);
        var canceledPublication = engine.Commit();

        Assert.False(rejected.IsSuccess);
        Assert.Equal("operation-not-found-or-not-owned", rejected.RejectionCode);
        Assert.True(canceled.IsSuccess);
        var canceledEvent = Assert.IsType<OperationCanceled>(Assert.Single(canceledPublication.Events));
        Assert.Equal("sleep", canceledEvent.Type);
        Assert.Equal("game time", canceledEvent.TargetHostname);

        TestGame.RunSteps(engine, 2);
        Assert.Empty(engine.Commit().Events);
    }
}
