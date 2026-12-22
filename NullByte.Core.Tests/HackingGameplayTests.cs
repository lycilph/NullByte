using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class HackingGameplayTests
{
    private static GameEngine CreateAtN00dles(GameSetup? setup = null)
    {
        var engine = TestGame.CreateUnlockedEngine(setup);
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    private static int StepsFor(TimeSpan duration) =>
        (int)Math.Ceiling(duration.Ticks / (double)TestGame.Options.FixedStep.Ticks);

    [Fact]
    public void HackCommand_InvalidThreads_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var tooFew = engine.ExecuteCommand(new HackCommand(0), Actor.Terminal);
        var tooMany = engine.ExecuteCommand(new HackCommand(1025), Actor.Terminal);

        Assert.False(tooFew.IsSuccess);
        Assert.Equal("invalid-threads", tooFew.RejectionCode);
        Assert.False(tooMany.IsSuccess);
        Assert.Equal("invalid-threads", tooMany.RejectionCode);
    }

    [Fact]
    public void HackCommand_HomeServer_IsRejectedAsNotHackable()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("server-not-hackable", result.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void HackCommand_RequiredLevelTooHigh_IsRejected()
    {
        var setup = TestSetup.Starter with
        {
            Servers =
            [
                .. TestSetup.Starter.Servers.Select(server =>
                    server.Hostname == "foodnstuff"
                        ? server with { StartingRootAccess = true }
                        : server)
            ]
        };
        var engine = CreateAtN00dles(setup);
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ConnectCommand("foodnstuff"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("hacking-level-too-low", result.RejectionCode);
    }

    [Fact]
    public void HackCommand_ValidTarget_StartsTimedOperationVisibleInView()
    {
        var engine = CreateAtN00dles();

        var result = engine.ExecuteCommand(new HackCommand(2), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.OperationId);
        Assert.Equal("n00dles", result.Value.TargetHostname);
        Assert.True(result.Value.Duration > TimeSpan.Zero);

        var started = engine.Commit();
        var operation = Assert.Single(started.View.Operations.Active);
        Assert.Equal(1, operation.Id);
        Assert.Equal("hack", operation.Type);
        Assert.Equal("n00dles", operation.TargetHostname);
        Assert.Equal(2, operation.Threads);
        Assert.Equal(Actor.Terminal, operation.Owner);
        Assert.Equal(TimeSpan.Zero, operation.Elapsed);
        Assert.Equal(0d, operation.Progress);

        var halfSteps = StepsFor(result.Value.Duration) / 2;
        TestGame.RunSteps(engine, halfSteps);
        var halfway = engine.Commit();
        var inProgress = Assert.Single(halfway.View.Operations.Active);
        Assert.True(inProgress.Progress is > 0.45 and < 0.55);
        Assert.Empty(halfway.Events);
    }

    [Fact]
    public void HackCommand_CompletionWithSuccessfulRoll_StealsMoneyAddsExperienceAndSecurity()
    {
        var engine = CreateAtN00dles(TestSetup.Starter with { RandomSeed = 0 });
        var started = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        Assert.True(started.IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, StepsFor(started.Value!.Duration));
        var publication = engine.Commit();

        Assert.Empty(publication.View.Operations.Active);
        var completed = Assert.IsType<HackCompleted>(Assert.Single(publication.Events));
        Assert.True(completed.Succeeded);
        Assert.True(completed.MoneyStolen > 0m);
        Assert.Equal(3.9d, completed.ExperienceGained, 6);
        Assert.Equal(3d + 0.002d, completed.SecurityAfter, 6);
        Assert.Equal(completed.MoneyStolen, publication.View.Player.Money);
        Assert.Equal(3.9d, publication.View.Player.HackingExperience, 6);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"));
        Assert.NotNull(details);
        Assert.Equal(25_000m - completed.MoneyStolen, details.Money);
    }

    [Fact]
    public void HackCommand_CompletionWithFailedRoll_LeavesMoneyAndSecurityUnchanged()
    {
        var engine = CreateAtN00dles(TestSetup.Starter with { RandomSeed = 2 });
        var started = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        Assert.True(started.IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, StepsFor(started.Value!.Duration));
        var publication = engine.Commit();

        Assert.Empty(publication.View.Operations.Active);
        var completed = Assert.IsType<HackCompleted>(Assert.Single(publication.Events));
        Assert.False(completed.Succeeded);
        Assert.Equal(0m, completed.MoneyStolen);
        Assert.Equal(3.9d * 0.25d, completed.ExperienceGained, 6);
        Assert.Equal(3d, completed.SecurityAfter, 6);
        Assert.Equal(0m, publication.View.Player.Money);
        Assert.Equal(3.9d * 0.25d, publication.View.Player.HackingExperience, 6);
    }

    [Fact]
    public void HackCommand_CompletionThatCrossesLevelThreshold_EmitsSkillLevelGained()
    {
        var threshold = HackingFormulas.CalculateExperienceForLevel(2, TestBalance.Default);
        var setup = TestSetup.Starter with { RandomSeed = 0, StartingHackingExperience = threshold - 1 };
        var engine = CreateAtN00dles(setup);
        var started = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        Assert.True(started.IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, StepsFor(started.Value!.Duration));
        var publication = engine.Commit();

        var completed = Assert.IsType<HackCompleted>(publication.Events[0]);
        Assert.True(completed.Succeeded);
        var levelGained = Assert.IsType<SkillLevelGained>(publication.Events[1]);
        Assert.Equal("hacking", levelGained.Skill);
        Assert.Equal(1, levelGained.PreviousLevel);
        Assert.Equal(2, levelGained.NewLevel);
        Assert.Equal(2, publication.View.Player.HackingLevel);
    }

    [Fact]
    public void CancelOperationCommand_OwnedOperation_MarksCanceledWithoutCompletion()
    {
        var owner = new Actor(ActorKind.Terminal, "first");
        var engine = CreateAtN00dles();
        var started = engine.ExecuteCommand(new HackCommand(), owner);
        engine.Commit();

        var rejected = engine.ExecuteCommand(new CancelOperationCommand(started.Value!.OperationId), Actor.Ui);
        Assert.False(rejected.IsSuccess);
        Assert.Equal("operation-not-found-or-not-owned", rejected.RejectionCode);

        var canceled = engine.ExecuteCommand(new CancelOperationCommand(started.Value.OperationId), owner);
        var publication = engine.Commit();

        Assert.True(canceled.IsSuccess);
        Assert.Empty(publication.View.Operations.Active);
        var canceledEvent = Assert.IsType<OperationCanceled>(Assert.Single(publication.Events));
        Assert.Equal(started.Value.OperationId, canceledEvent.OperationId);
        Assert.Equal("hack", canceledEvent.Type);

        TestGame.RunSteps(engine, StepsFor(started.Value.Duration));
        var afterDuration = engine.Commit();
        Assert.Empty(afterDuration.Events);
        Assert.Equal(0m, afterDuration.View.Player.Money);
    }

    [Fact]
    public void CancelOwnedOperationsCommand_CancelsOnlyMatchingOwner()
    {
        var terminal = Actor.Terminal;
        var ui = Actor.Ui;
        var engine = CreateAtN00dles();
        engine.ExecuteCommand(new HackCommand(), terminal);
        engine.ExecuteCommand(new HackCommand(), ui);
        engine.ExecuteCommand(new HackCommand(), terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new CancelOwnedOperationsCommand(), terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        var remaining = Assert.Single(publication.View.Operations.Active);
        Assert.Equal(ui, remaining.Owner);
        Assert.Equal(2, publication.Events.OfType<OperationCanceled>().Count());
    }

    [Fact]
    public void Hacking_WithSameSeed_ProducesIdenticalOutcome()
    {
        GamePublication Run()
        {
            var engine = CreateAtN00dles(TestSetup.Starter with { RandomSeed = 7 });
            var started = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
            engine.Commit();
            TestGame.RunSteps(engine, StepsFor(started.Value!.Duration));
            return engine.Commit();
        }

        var first = Run();
        var second = Run();

        Assert.Equal(first.View.Player, second.View.Player);
        Assert.Empty(first.View.Operations.Active);
        Assert.Empty(second.View.Operations.Active);
        Assert.Equal(first.Events.Length, second.Events.Length);
        for (var index = 0; index < first.Events.Length; index++)
            Assert.Equal(first.Events[index], second.Events[index]);
    }

    [Fact]
    public void SetHackingLevelCommand_HigherLevel_SetsThresholdPlusOneExperienceAndEmitsSkillLevelGained()
    {
        var engine = TestGame.CreateEngine();
        var expectedExperience =
            HackingFormulas.CalculateExperienceForLevel(5, TestBalance.Default) + 1d;

        var result = engine.ExecuteCommand(new SetHackingLevelCommand(5), Actor.Ui);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value!.HackingLevel);
        Assert.Equal(expectedExperience, result.Value.HackingExperience);
        Assert.Equal(5, publication.View.Player.HackingLevel);
        Assert.Equal(expectedExperience, publication.View.Player.HackingExperience);
        var gained = Assert.IsType<SkillLevelGained>(Assert.Single(publication.Events));
        Assert.Equal("hacking", gained.Skill);
        Assert.Equal(1, gained.PreviousLevel);
        Assert.Equal(5, gained.NewLevel);
    }

    [Fact]
    public void SetHackingLevelCommand_LowerLevel_SetsExperienceWithoutSkillLevelGained()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            StartingHackingExperience =
                HackingFormulas.CalculateExperienceForLevel(10, TestBalance.Default) + 5d
        });
        var expectedExperience =
            HackingFormulas.CalculateExperienceForLevel(3, TestBalance.Default) + 1d;

        var result = engine.ExecuteCommand(new SetHackingLevelCommand(3), Actor.Ui);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value!.HackingLevel);
        Assert.Equal(expectedExperience, result.Value.HackingExperience);
        Assert.Equal(3, publication.View.Player.HackingLevel);
        Assert.Equal(expectedExperience, publication.View.Player.HackingExperience);
        Assert.Empty(publication.Events);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void SetHackingLevelCommand_InvalidOrUnrepresentableLevel_IsRejectedWithoutMutation(int level)
    {
        var engine = TestGame.CreateEngine();
        var originalExperience = engine.Current.Player.HackingExperience;

        var result = engine.ExecuteCommand(new SetHackingLevelCommand(level), Actor.Ui);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.NotNull(result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(originalExperience, publication.View.Player.HackingExperience);
        Assert.Equal(1, publication.View.Player.HackingLevel);
    }

    [Fact]
    public void SetSimulationSpeedCommand_ValidSpeed_UpdatesClock()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new SetSimulationSpeedCommand(2), Actor.Ui);

        Assert.True(result.IsSuccess);
        Assert.Equal(2d, result.Value);
        Assert.Equal(2d, engine.Clock.Speed);
        Assert.False(engine.Clock.IsPaused);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.05)]
    [InlineData(1000)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void SetSimulationSpeedCommand_InvalidSpeed_IsRejected(double speed)
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new SetSimulationSpeedCommand(speed), Actor.Ui);

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid-speed", result.RejectionCode);
        Assert.Equal(1d, engine.Clock.Speed);
    }

    [Fact]
    public void Advance_SpeedMultiplier_ScalesElapsedTime()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new SetSimulationSpeedCommand(2), Actor.Ui);

        var steps = engine.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(4, steps);
        Assert.Equal(TimeSpan.FromMilliseconds(200), engine.Clock.Elapsed);
    }

    [Fact]
    public void Advance_WhilePaused_SkipsSimulationUntilResumed()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new SetPausedCommand(true), Actor.Ui);

        Assert.Equal(0, engine.Advance(TimeSpan.FromSeconds(10)));
        Assert.Equal(TimeSpan.Zero, engine.Clock.Elapsed);
        Assert.True(engine.Clock.IsPaused);

        engine.ExecuteCommand(new SetPausedCommand(false), Actor.Ui);
        Assert.Equal(1, engine.Advance(TimeSpan.FromMilliseconds(50)));
        Assert.Equal(TimeSpan.FromMilliseconds(50), engine.Clock.Elapsed);
        Assert.False(engine.Clock.IsPaused);
    }
}
