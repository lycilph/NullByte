using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class TargetedGameplayTests
{
    private static GameEngine CreateScannedEngine(GameSetup? setup = null)
    {
        var engine = TestGame.CreateEngine(setup ?? TestSetup.Starter);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    [Fact]
    public void HackCommand_ExplicitHostname_TargetsServerWithoutMovingPlayer()
    {
        var engine = CreateScannedEngine();
        TestGame.ExecuteSuccess(engine, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var started = TestGame.ExecuteSuccess(engine, new HackCommand(1, " N00DLES "), Actor.Script("s1"));
        var startedPublication = engine.Commit();

        Assert.Equal("n00dles", started.TargetHostname);
        var operation = Assert.Single(startedPublication.View.Operations.Active);
        Assert.Equal("n00dles", operation.TargetHostname);
        Assert.Equal("home", startedPublication.View.Player.CurrentServer);
        Assert.Equal("notes", startedPublication.View.Player.CurrentDirectory);

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        var completed = engine.Commit();
        var hack = Assert.IsType<HackCompleted>(Assert.Single(completed.Events));
        Assert.Equal("n00dles", hack.TargetHostname);
        Assert.True(hack.Succeeded);
        Assert.True(hack.MoneyStolen > 0m);
        Assert.Equal("home", completed.View.Player.CurrentServer);
        Assert.Equal("notes", completed.View.Player.CurrentDirectory);
        Assert.Equal("home", engine.ExecuteQuery(new GetPlayerProfileQuery()).CurrentServer);
    }

    [Fact]
    public void GrowWeakenAndBackdoor_ExplicitHostname_TargetNamedServer()
    {
        var engine = CreateScannedEngine();

        var grow = TestGame.ExecuteSuccess(engine, new GrowCommand(1, "n00dles"), Actor.Script("s1"));
        engine.Commit();
        TestGame.RunSteps(engine, TestGame.StepsFor(grow.Duration));
        var growPublication = engine.Commit();
        var growCompleted = Assert.IsType<GrowCompleted>(Assert.Single(growPublication.Events));
        Assert.Equal("n00dles", growCompleted.TargetHostname);
        Assert.True(growCompleted.MoneyGrown > 0m);

        var weaken = TestGame.ExecuteSuccess(engine, new WeakenCommand(1, "n00dles"), Actor.Script("s1"));
        engine.Commit();
        TestGame.RunSteps(engine, TestGame.StepsFor(weaken.Duration));
        var weakenPublication = engine.Commit();
        var weakenCompleted = Assert.IsType<WeakenCompleted>(Assert.Single(weakenPublication.Events));
        Assert.Equal("n00dles", weakenCompleted.TargetHostname);
        Assert.True(weakenCompleted.SecurityReduced > 0d);

        var backdoor = TestGame.ExecuteSuccess(engine, new BackdoorCommand("n00dles"), Actor.Script("s1"));
        engine.Commit();
        TestGame.RunSteps(engine, TestGame.StepsFor(backdoor.Duration));
        var backdoorPublication = engine.Commit();
        var backdoorCompleted = Assert.IsType<BackdoorCompleted>(Assert.Single(backdoorPublication.Events));
        Assert.Equal("n00dles", backdoorCompleted.TargetHostname);
        Assert.True(engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!.HasBackdoor);
        Assert.Equal("home", backdoorPublication.View.Player.CurrentServer);
    }

    [Fact]
    public void NukeCommand_ExplicitHostname_GrantsRootToNamedServerWithoutMovingPlayer()
    {
        var setup = TestSetup.Starter with
        {
            Servers =
            [
                .. TestSetup.Starter.Servers.Select(server =>
                    server.Hostname == "n00dles"
                        ? server with { StartingRootAccess = false }
                        : server)
            ]
        };
        var engine = CreateScannedEngine(setup);

        var result = TestGame.ExecuteSuccess(engine, new NukeCommand("n00dles"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("n00dles", result.Hostname);
        var rooted = Assert.IsType<RootAccessGranted>(Assert.Single(publication.Events));
        Assert.Equal("n00dles", rooted.Hostname);
        Assert.True(engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!.HasRootAccess);
        Assert.Equal("home", publication.View.Player.CurrentServer);
    }

    [Fact]
    public void OpenServerPortCommand_ExplicitHostname_OpensPortOnNamedServerWithoutMovingPlayer()
    {
        var engine = CreateScannedEngine();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();

        var result = TestGame.ExecuteSuccess(
            engine,
            new OpenServerPortCommand(ServerPort.Ssh, "kiosk-04"),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("kiosk-04", result.Hostname);
        var opened = Assert.IsType<ServerPortOpened>(Assert.Single(publication.Events));
        Assert.Equal("kiosk-04", opened.Hostname);
        Assert.Equal([ServerPort.Ssh], engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"))!.OpenPorts);
        Assert.Equal("home", publication.View.Player.CurrentServer);
    }

    [Theory]
    [InlineData("missing", "server-not-found")]
    [InlineData("   ", "server-not-found")]
    [InlineData("foodnstuff", "server-not-discovered")]
    public void TargetedServerCommands_InvalidOrUndiscoveredHostname_AreRejectedWithoutMutation(
        string hostname,
        string expectedCode)
    {
        var engine = CreateScannedEngine();
        var originalMoney = engine.Current.Player.Money;
        var beforeDetails = engine.ExecuteQuery(new GetServerDetailsQuery("home"))!;

        var hack = engine.ExecuteCommand(new HackCommand(1, hostname), Actor.Script("s1"));
        var grow = engine.ExecuteCommand(new GrowCommand(1, hostname), Actor.Script("s1"));
        var weaken = engine.ExecuteCommand(new WeakenCommand(1, hostname), Actor.Script("s1"));
        var backdoor = engine.ExecuteCommand(new BackdoorCommand(hostname), Actor.Script("s1"));
        var nuke = engine.ExecuteCommand(new NukeCommand(hostname), Actor.Script("s1"));
        var open = engine.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ssh, hostname), Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal(expectedCode, hack.RejectionCode);
        Assert.Equal(expectedCode, grow.RejectionCode);
        Assert.Equal(expectedCode, weaken.RejectionCode);
        Assert.Equal(expectedCode, backdoor.RejectionCode);
        Assert.Equal(expectedCode, nuke.RejectionCode);
        Assert.Equal(expectedCode, open.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Operations.Active);
        Assert.Equal(originalMoney, publication.View.Player.Money);
        Assert.Equal(beforeDetails.HasRootAccess, engine.ExecuteQuery(new GetServerDetailsQuery("home"))!.HasRootAccess);
    }

    [Fact]
    public void TargetedRootRequiredCommands_NonRootTarget_AreRejectedWithStableCode()
    {
        var engine = CreateScannedEngine();

        var hack = engine.ExecuteCommand(new HackCommand(1, "kiosk-04"), Actor.Script("s1"));
        var grow = engine.ExecuteCommand(new GrowCommand(1, "kiosk-04"), Actor.Script("s1"));
        var weaken = engine.ExecuteCommand(new WeakenCommand(1, "kiosk-04"), Actor.Script("s1"));
        var backdoor = engine.ExecuteCommand(new BackdoorCommand("kiosk-04"), Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal("root-access-required", hack.RejectionCode);
        Assert.Equal("root-access-required", grow.RejectionCode);
        Assert.Equal("root-access-required", weaken.RejectionCode);
        Assert.Equal("root-access-required", backdoor.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Operations.Active);
        Assert.False(engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"))!.HasRootAccess);
    }

    [Fact]
    public void ServerDetailsAndOverviewIncludeStableServerIds()
    {
        var engine = CreateScannedEngine();

        var details = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"));
        var overview = engine.ExecuteQuery(new GetNetworkOverviewQuery());

        Assert.NotNull(details);
        Assert.Equal(TestSetup.N00dlesId, details.ServerId);
        var byId = engine.ExecuteQuery(new GetServerDetailsByIdQuery(TestSetup.N00dlesId));
        Assert.NotNull(byId);
        Assert.Equal("n00dles", byId.Hostname);
        Assert.Null(engine.ExecuteQuery(new GetServerDetailsByIdQuery(TestSetup.MissingId)));
        var summary = Assert.Single(overview.Servers, server => server.Hostname == "n00dles");
        Assert.Equal(TestSetup.N00dlesId, summary.ServerId);
    }
}
