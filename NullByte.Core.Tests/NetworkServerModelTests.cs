using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;

using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class NetworkServerModelTests
{
    private static ServerDefinition Server(string hostname) =>
        TestSetup.Starter.Servers.Single(server => server.Hostname == hostname);

    private static GameEngine CreateAtN00dles(GameSetup? setup = null)
    {
        var engine = TestGame.CreateUnlockedEngine(setup);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    private static GameEngine CreateAtKiosk(GameSetup? setup = null)
    {
        var resolved = setup ?? TestSetup.Starter;
        resolved = resolved with
        {
            InitialUnlocks = [.. resolved.InitialUnlocks, UnlockIds.ActionNuke]
        };
        var engine = TestGame.CreateUnlockedEngine(resolved);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("kiosk-04"), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    private static void SetHackingLevel(GameEngine engine, int level)
    {
        TestGame.ExecuteSuccess(engine, new SetHackingLevelCommand(level), Actor.Ui);
        engine.Commit();
    }

    private static void BuyBruteSsh(GameEngine engine)
    {
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();
    }

    private static GameSetup WithServer(GameSetup setup, string hostname, Func<ServerDefinition, ServerDefinition> edit) =>
        setup with
        {
            Servers =
            [
                .. setup.Servers.Select(server =>
                    string.Equals(server.Hostname, hostname, StringComparison.OrdinalIgnoreCase)
                        ? edit(server)
                        : server)
            ]
        };

    [Fact]
    public void GameContent_Starter_DefinesBruteSshPortOpeningProgram()
    {
        var program = TestContent.Starter.FindProgram(GameContent.BruteSshProgramId);

        Assert.NotNull(program);
        Assert.Equal("brutessh", program!.Id);
        Assert.Equal("BruteSSH", program.Name);
        Assert.False(string.IsNullOrWhiteSpace(program.Description));
        Assert.Equal(1_000m, program.Price);
        Assert.Collection(
            program.Effects,
            item => Assert.Equal(UnlockIds.PortSsh, Assert.IsType<GrantUnlockEffect>(item).UnlockId),
            item =>
            {
                var effect = Assert.IsType<OpenServerPortEffect>(item);
                Assert.Equal(ServerPort.Ssh, effect.Port);
                Assert.Equal("ssh", effect.Port.ToString().ToLowerInvariant());
            });
    }

    [Theory]
    [InlineData("duplicate-port")]
    [InlineData("undefined-port")]
    [InlineData("required-exceeds-supported")]
    [InlineData("negative-required")]
    public void GameSetup_InvalidServerPortDefinition_IsRejected(string caseName)
    {
        var kiosk = Server("kiosk-04");
        var invalid = caseName switch
        {
            "duplicate-port" => kiosk with { SupportedPorts = [ServerPort.Ssh, ServerPort.Ssh] },
            "undefined-port" => kiosk with { SupportedPorts = [(ServerPort)99] },
            "required-exceeds-supported" => kiosk with { RequiredPorts = 2 },
            "negative-required" => kiosk with { RequiredPorts = -1 },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };
        var setup = WithServer(TestSetup.Starter, "kiosk-04", _ => invalid);

        Assert.ThrowsAny<ArgumentException>(() => TestGame.CreateEngine(setup));
    }

    public static TheoryData<string> InvalidProgramContentCases => new()
    {
        "blank-id",
        "duplicate-id",
        "blank-name",
        "blank-description",
        "blank-tagline",
        "undefined-category",
        "negative-price",
        "empty-effects",
        "null-effect",
        "undefined-port",
        "duplicate-port",
        "unsupported-effect"
    };

    [Theory]
    [MemberData(nameof(InvalidProgramContentCases))]
    public void GameContent_InvalidProgramDefinition_IsRejected(string caseName)
    {
        var valid = new ProgramDefinition(
            "valid-program",
            "Valid Program",
            "A valid program definition.",
            "A valid tagline.",
            ProgramCategory.PortOpener,
            10m,
            [new OpenServerPortEffect(ServerPort.Ssh)]);
        var definition = caseName switch
        {
            "blank-id" => valid with { Id = " " },
            "duplicate-id" => valid,
            "blank-name" => valid with { Name = " " },
            "blank-description" => valid with { Description = " " },
            "blank-tagline" => valid with { Tagline = " " },
            "undefined-category" => valid with { Category = (ProgramCategory)99 },
            "negative-price" => valid with { Price = -1m },
            "empty-effects" => valid with { Effects = [] },
            "null-effect" => valid with { Effects = [null!] },
            "undefined-port" => valid with { Effects = [new OpenServerPortEffect((ServerPort)99)] },
            "duplicate-port" => valid with
            {
                Effects = [new OpenServerPortEffect(ServerPort.Ssh), new OpenServerPortEffect(ServerPort.Ssh)]
            },
            "unsupported-effect" => valid with { Effects = [new UnsupportedProgramEffect()] },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };
        var programs = caseName == "duplicate-id"
            ? new[] { definition, definition }
            : new[] { definition };
        var content = TestContent.Starter with { Programs = [.. programs] };

        Assert.ThrowsAny<ArgumentException>(() =>
            TestGame.CreateEngine(TestSetup.Starter with { Content = content }));
    }

    [Fact]
    public void PurchaseProgramCommand_ValidPurchase_DeductsPriceOwnsProgramAndEmitsEvent()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_500m), Actor.Terminal);
        engine.Commit();

        var purchased = TestGame.ExecuteSuccess(
            engine,
            new PurchaseProgramCommand(" BRUTESSH "),
            Actor.Terminal);

        Assert.Equal(GameContent.BruteSshProgramId, purchased.ProgramId);
        Assert.Equal("BruteSSH", purchased.Name);
        Assert.Equal(1_000m, purchased.Price);
        var publication = engine.Commit();
        Assert.Equal(500m, publication.View.Player.Money);
        var programPurchased = Assert.IsType<ProgramPurchased>(Assert.Single(publication.Events));
        Assert.Equal(GameContent.BruteSshProgramId, programPurchased.ProgramId);
        Assert.Equal(1_000m, programPurchased.Price);

        var catalog = engine.ExecuteQuery(new GetProgramCatalogQuery());
        var offer = Assert.Single(catalog.Offers);
        Assert.True(offer.IsOwned);
        Assert.Equal(ProgramAvailability.AlreadyOwned, offer.Availability);

        var repeated = engine.ExecuteCommand(new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        Assert.False(repeated.IsSuccess);
        Assert.Equal("program-already-owned", repeated.RejectionCode);
        Assert.Empty(engine.Commit().Events);
        Assert.Equal(500m, engine.Current.Player.Money);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("missing-program")]
    public void PurchaseProgramCommand_UnknownOrBlankId_IsRejectedWithoutMutation(string programId)
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new PurchaseProgramCommand(programId), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("program-not-found", result.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.False(Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers).IsOwned);
    }

    [Fact]
    public void PurchaseProgramCommand_InsufficientFunds_IsRejectedWithoutMutationOrEvents()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(999m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("insufficient-funds", result.RejectionCode);
        Assert.Contains("1,000", result.Message, StringComparison.Ordinal);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(999m, publication.View.Player.Money);
        Assert.False(Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers).IsOwned);
    }

    [Fact]
    public void GetProgramCatalogQuery_ReportsAvailabilityOwnershipEffectsAndMetadata()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter);
        var initial = Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers);
        Assert.Equal(ProgramAvailability.InsufficientFunds, initial.Availability);
        Assert.False(initial.IsOwned);
        Assert.Equal("BruteSSH", initial.Name);
        Assert.False(string.IsNullOrWhiteSpace(initial.Description));
        Assert.Equal("Force the front door.", initial.Tagline);
        Assert.Equal(ProgramCategory.PortOpener, initial.Category);
        Assert.Equal(1_000m, initial.Price);
        Assert.Collection(
            initial.Effects,
            item => Assert.IsType<GrantUnlockEffect>(item),
            item => Assert.IsType<OpenServerPortEffect>(item));

        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        engine.Commit();
        Assert.Equal(
            ProgramAvailability.Available,
            Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers).Availability);

        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();
        Assert.Equal(
            ProgramAvailability.AlreadyOwned,
            Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers).Availability);
    }

    [Fact]
    public void AnalyzeCommand_CurrentServer_StartsFixedTwoSecondOperationAndEmitsDetailsAtCompletion()
    {
        var engine = CreateAtKiosk();

        var started = TestGame.ExecuteSuccess(engine, new AnalyzeCommand(), Actor.Terminal);
        Assert.Equal("kiosk-04", started.TargetHostname);
        Assert.Equal(TimeSpan.FromSeconds(2), started.Duration);
        var publication = engine.Commit();
        var operation = Assert.Single(publication.View.Operations.Active);
        Assert.Equal("analyze", operation.Type);
        Assert.Equal("kiosk-04", operation.TargetHostname);
        Assert.Equal(1, operation.Threads);
        Assert.Equal(Actor.Terminal, operation.Owner);
        Assert.Equal(TimeSpan.FromSeconds(2), operation.Duration);
        Assert.Equal(TimeSpan.Zero, operation.Elapsed);

        var halfwaySteps = TestGame.StepsFor(TimeSpan.FromSeconds(1));
        TestGame.RunSteps(engine, halfwaySteps);
        var halfway = engine.Commit();
        var active = Assert.Single(halfway.View.Operations.Active);
        Assert.InRange(active.Progress, 0.49, 0.51);
        Assert.Empty(halfway.Events);

        TestGame.RunSteps(engine, TestGame.StepsFor(TimeSpan.FromSeconds(2)) - halfwaySteps);
        var completed = engine.Commit();
        Assert.Empty(completed.View.Operations.Active);
        var analyze = Assert.IsType<AnalyzeCompleted>(Assert.Single(completed.Events));
        Assert.Equal(started.OperationId, analyze.OperationId);
        var result = analyze.Result;
        Assert.Equal("kiosk-04", result.Hostname);
        Assert.False(result.HasRootAccess);
        Assert.False(result.HasBackdoor);
        Assert.Equal(1, result.RequiredPorts);
        Assert.Equal([new AnalyzePortStatus(ServerPort.Ssh, false)], result.Ports);
        Assert.Equal(60_000m, result.Money);
        Assert.Equal(120_000m, result.MaximumMoney);
        Assert.Equal(5d, result.Security);
        Assert.Equal(2d, result.MinimumSecurity);
        Assert.Equal(3, result.RequiredHackingLevel);
        Assert.Equal(25d, result.GrowthParameter);
        Assert.Equal(5d, result.BaseDifficulty);
        Assert.Equal(4d, result.RamGb);

        var details = engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"));
        Assert.NotNull(details);
        Assert.False(details.HasRootAccess);
        Assert.Empty(details.OpenPorts);
        Assert.Equal(60_000m, details.Money);
    }

    [Fact]
    public void AnalyzeCommand_ConfiguredBalanceDuration_ControlsOperationTiming()
    {
        var setup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with { AnalyzeDurationSeconds = 3.5 }
        };
        var engine = CreateAtKiosk(setup);

        var started = TestGame.ExecuteSuccess(engine, new AnalyzeCommand(), Actor.Terminal);
        Assert.Equal(TimeSpan.FromSeconds(3.5), started.Duration);
        engine.Commit();

        TestGame.RunSteps(engine, TestGame.StepsFor(TimeSpan.FromSeconds(3)));
        Assert.Empty(engine.Commit().Events);

        TestGame.RunSteps(engine, TestGame.StepsFor(TimeSpan.FromSeconds(3.5)) - TestGame.StepsFor(TimeSpan.FromSeconds(3)));
        var completed = engine.Commit();
        var analyze = Assert.IsType<AnalyzeCompleted>(Assert.Single(completed.Events));
        Assert.Equal(started.OperationId, analyze.OperationId);
    }

    [Fact]
    public void AnalyzeCommand_DiscoveredServer_WorksWithoutConnectionAndReadsStateAtCompletion()
    {
        var engine = TestGame.CreateUnlockedEngine(TestSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.ActionNuke]
        });
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();

        var started = TestGame.ExecuteSuccess(engine, new AnalyzeCommand(" KIOSK-04 "), Actor.Terminal);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new ConnectCommand("kiosk-04"), Actor.Terminal);
        SetHackingLevel(engine, 5);
        TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new NukeCommand(), Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        var completed = engine.Commit();
        var analyze = Assert.Single(completed.Events.OfType<AnalyzeCompleted>());
        Assert.Equal("kiosk-04", analyze.Result.Hostname);
        Assert.True(analyze.Result.HasRootAccess);
        Assert.Equal([new AnalyzePortStatus(ServerPort.Ssh, true)], analyze.Result.Ports);
    }

    [Fact]
    public void AnalyzeCommand_UnknownOrUndiscoveredTarget_IsRejectedAndCancelPreventsCompletion()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter);

        var undiscovered = engine.ExecuteCommand(new AnalyzeCommand("kiosk-04"), Actor.Terminal);
        Assert.False(undiscovered.IsSuccess);
        Assert.Equal("server-not-discovered", undiscovered.RejectionCode);
        var unknown = engine.ExecuteCommand(new AnalyzeCommand("missing"), Actor.Terminal);
        Assert.False(unknown.IsSuccess);
        Assert.Equal("server-not-found", unknown.RejectionCode);
        var blank = engine.ExecuteCommand(new AnalyzeCommand(" "), Actor.Terminal);
        Assert.False(blank.IsSuccess);
        Assert.Equal("server-not-found", blank.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();
        var started = TestGame.ExecuteSuccess(engine, new AnalyzeCommand("kiosk-04"), Actor.Terminal);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new CancelOperationCommand(started.OperationId), Actor.Terminal);
        var canceledPublication = engine.Commit();
        var canceled = Assert.IsType<OperationCanceled>(Assert.Single(canceledPublication.Events));
        Assert.Equal("analyze", canceled.Type);
        Assert.Equal("kiosk-04", canceled.TargetHostname);

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void OpenServerPortCommand_RequiresSupportedPortOwnedProgramAndOpenState()
    {
        var engine = CreateAtKiosk();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        engine.Commit();

        var invalidPort = engine.ExecuteCommand(new OpenServerPortCommand((ServerPort)99), Actor.Terminal);
        Assert.False(invalidPort.IsSuccess);
        Assert.Equal("invalid-port", invalidPort.RejectionCode);

        var unsupported = engine.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ftp), Actor.Terminal);
        Assert.False(unsupported.IsSuccess);
        Assert.Equal("port-not-supported", unsupported.RejectionCode);

        var missingProgram = engine.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.False(missingProgram.IsSuccess);
        Assert.Equal("program-required", missingProgram.RejectionCode);
        var rejectedPublication = engine.Commit();
        Assert.Empty(rejectedPublication.Events);
        Assert.Empty(engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"))!.OpenPorts);

        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();
        var opened = TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.Equal("kiosk-04", opened.Hostname);
        Assert.Equal(ServerPort.Ssh, opened.Port);
        Assert.Equal(1, opened.OpenedPorts);
        Assert.Equal(1, opened.RequiredPorts);
        var publication = engine.Commit();
        var portOpened = Assert.IsType<ServerPortOpened>(Assert.Single(publication.Events));
        Assert.Equal("kiosk-04", portOpened.Hostname);
        Assert.Equal(ServerPort.Ssh, portOpened.Port);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"));
        Assert.NotNull(details);
        Assert.Equal([ServerPort.Ssh], details.SupportedPorts);
        Assert.Equal([ServerPort.Ssh], details.OpenPorts);
        Assert.Equal(1, details.RequiredPorts);
        Assert.False(details.HasRootAccess);
        Assert.False(details.HasBackdoor);

        var repeated = engine.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.False(repeated.IsSuccess);
        Assert.Equal("port-already-open", repeated.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void OpenServerPortCommand_ServerWithoutSupportedPorts_IsRejectedWithoutMutation()
    {
        var engine = CreateAtN00dles();
        BuyBruteSsh(engine);

        var result = engine.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("port-not-supported", result.RejectionCode);
        Assert.Empty(engine.Commit().Events);
        Assert.Empty(engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!.OpenPorts);
    }

    [Fact]
    public void NukeCommand_RequiresLevelAndOpenPortsThenGrantsRootOnce()
    {
        var engine = CreateAtKiosk();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal);
        engine.Commit();

        var tooLow = engine.ExecuteCommand(new NukeCommand(), Actor.Terminal);
        Assert.False(tooLow.IsSuccess);
        Assert.Equal("hacking-level-too-low", tooLow.RejectionCode);

        SetHackingLevel(engine, 5);
        var missingPorts = engine.ExecuteCommand(new NukeCommand(), Actor.Terminal);
        Assert.False(missingPorts.IsSuccess);
        Assert.Equal("not-enough-open-ports", missingPorts.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.False(engine.Commit().View.Player.HasRootAccess);
        var nuked = TestGame.ExecuteSuccess(engine, new NukeCommand(), Actor.Terminal);
        Assert.Equal("kiosk-04", nuked.Hostname);
        var publication = engine.Commit();
        var rooted = Assert.IsType<RootAccessGranted>(Assert.Single(publication.Events));
        Assert.True(publication.View.Player.HasRootAccess);
        Assert.Equal("kiosk-04", rooted.Hostname);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"));
        Assert.NotNull(details);
        Assert.True(details.HasRootAccess);

        var repeated = engine.ExecuteCommand(new NukeCommand(), Actor.Terminal);
        Assert.False(repeated.IsSuccess);
        Assert.Equal("already-rooted", repeated.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var home = TestGame.CreateEngine(TestSetup.Starter);
        var notHackable = home.ExecuteCommand(new NukeCommand(), Actor.Terminal);
        Assert.Equal("server-not-hackable", notHackable.RejectionCode);
    }

    [Fact]
    public void RootGatedCommands_WithoutRoot_AreRejectedWithoutMutationOrEvents()
    {
        var engine = CreateAtKiosk();
        SetHackingLevel(engine, 5);

        var hack = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        var grow = engine.ExecuteCommand(new GrowCommand(), Actor.Terminal);
        var weaken = engine.ExecuteCommand(new WeakenCommand(), Actor.Terminal);
        var backdoor = engine.ExecuteCommand(new BackdoorCommand(), Actor.Terminal);
        Assert.Equal("root-access-required", hack.RejectionCode);
        Assert.Equal("root-access-required", grow.RejectionCode);
        Assert.Equal("root-access-required", weaken.RejectionCode);
        Assert.Equal("root-access-required", backdoor.RejectionCode);

        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Operations.Active);
        Assert.False(engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"))!.HasRootAccess);
    }

    [Fact]
    public void GrowWeakenHackCycle_OnRootedServer_CompletesTimedOperationsAndUpdatesState()
    {
        var engine = CreateAtN00dles(TestSetup.Starter with { RandomSeed = 0 });
        var balance = TestBalance.Default;
        var targetDefinition = Server("n00dles");

        var growStarted = TestGame.ExecuteSuccess(engine, new GrowCommand(2), Actor.Terminal);
        var afterStart = engine.Commit();
        var activeGrow = Assert.Single(afterStart.View.Operations.Active);
        Assert.Equal("grow", activeGrow.Type);
        Assert.Equal("n00dles", activeGrow.TargetHostname);
        Assert.Equal(2, activeGrow.Threads);
        Assert.Equal(
            HackingFormulas.CalculateGrowDuration(1, new ServerState(targetDefinition), balance),
            growStarted.Duration);
        Assert.Equal(Actor.Terminal, activeGrow.Owner);

        TestGame.RunSteps(engine, TestGame.StepsFor(growStarted.Duration));
        var growPublication = engine.Commit();
        var growCompleted = Assert.IsType<GrowCompleted>(Assert.Single(growPublication.Events));
        Assert.Empty(growPublication.View.Operations.Active);
        Assert.True(growCompleted.MoneyGrown > 0m);
        var afterGrow = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!;
        Assert.Equal(25_000m + growCompleted.MoneyGrown, afterGrow.Money);
        Assert.True(afterGrow.Money <= afterGrow.MaximumMoney);
        Assert.Equal(3d + balance.GrowSecurityIncrease * 2d, growCompleted.SecurityAfter, 6);
        Assert.Equal(growCompleted.SecurityAfter, afterGrow.Security, 6);
        Assert.Equal(7.8d, growCompleted.ExperienceGained, 6);
        Assert.Equal(7.8d, growPublication.View.Player.HackingExperience, 6);

        var weakenStarted = TestGame.ExecuteSuccess(engine, new WeakenCommand(2), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, TestGame.StepsFor(weakenStarted.Duration));
        var weakenPublication = engine.Commit();
        var weakenCompleted = Assert.IsType<WeakenCompleted>(Assert.Single(weakenPublication.Events));
        Assert.Equal(balance.WeakenSecurityDecrease * 2d, weakenCompleted.SecurityReduced, 6);
        Assert.Equal(afterGrow.Security - balance.WeakenSecurityDecrease * 2d, weakenCompleted.SecurityAfter, 6);
        var afterWeaken = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!;
        Assert.Equal(weakenCompleted.SecurityAfter, afterWeaken.Security, 6);
        Assert.Equal(7.8d, weakenCompleted.ExperienceGained, 6);
        Assert.Equal(15.6d, weakenPublication.View.Player.HackingExperience, 6);

        var hackStarted = TestGame.ExecuteSuccess(engine, new HackCommand(1), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, TestGame.StepsFor(hackStarted.Duration));
        var hackPublication = engine.Commit();
        var hackCompleted = Assert.Single(hackPublication.Events.OfType<HackCompleted>());
        Assert.True(hackCompleted.Succeeded);
        Assert.True(hackCompleted.MoneyStolen > 0m);
        Assert.Equal(0m, hackPublication.View.Player.Money - hackCompleted.MoneyStolen);
    }

    [Fact]
    public void GrowCommand_AtMaximumMoney_AddsNoMoneyButRaisesSecurityAndAwardsExperience()
    {
        var setup = WithServer(
            TestSetup.Starter with { RandomSeed = 0 },
            "n00dles",
            server => server with { StartingMoney = 50_000m, MaximumMoney = 50_000m });
        var engine = CreateAtN00dles(setup);
        var started = TestGame.ExecuteSuccess(engine, new GrowCommand(1), Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        var publication = engine.Commit();
        var grow = Assert.IsType<GrowCompleted>(Assert.Single(publication.Events));

        Assert.Equal(0m, grow.MoneyGrown);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!;
        Assert.Equal(50_000m, details.Money);
        Assert.Equal(3d + TestBalance.Default.GrowSecurityIncrease, details.Security, 6);
        Assert.True(grow.ExperienceGained > 0d);
    }

    [Fact]
    public void WeakenCommand_AtMinimumSecurity_RemovesNoSecurityButAwardsExperience()
    {
        var setup = WithServer(
            TestSetup.Starter with { RandomSeed = 0 },
            "n00dles",
            server => server with { MinimumSecurity = 2d, StartingSecurity = 2d });
        var engine = CreateAtN00dles(setup);
        var started = TestGame.ExecuteSuccess(engine, new WeakenCommand(1), Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        var publication = engine.Commit();
        var weaken = Assert.IsType<WeakenCompleted>(Assert.Single(publication.Events));

        Assert.Equal(0d, weaken.SecurityReduced);
        Assert.Equal(2d, weaken.SecurityAfter);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("n00dles"))!;
        Assert.Equal(2d, details.Security);
        Assert.True(weaken.ExperienceGained > 0d);
    }

    [Fact]
    public void BackdoorCommand_RootedServer_InstallsAfterTimedOperationAndAllowsDirectConnect()
    {
        var setup = WithServer(
            TestSetup.Starter with { RandomSeed = 0 },
            "foodnstuff",
            server => server with { StartingRootAccess = true });
        var engine = TestGame.CreateUnlockedEngine(setup);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new HomeCommand(), Actor.Terminal);
        engine.Commit();
        var nonAdjacent = engine.ExecuteCommand(new ConnectCommand("foodnstuff"), Actor.Terminal);
        Assert.False(nonAdjacent.IsSuccess);
        Assert.Equal("server-not-adjacent", nonAdjacent.RejectionCode);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("foodnstuff"), Actor.Terminal);
        engine.Commit();
        var tooLow = engine.ExecuteCommand(new BackdoorCommand(), Actor.Terminal);
        Assert.False(tooLow.IsSuccess);
        Assert.Equal("hacking-level-too-low", tooLow.RejectionCode);
        engine.Commit();

        SetHackingLevel(engine, 10);
        var started = TestGame.ExecuteSuccess(engine, new BackdoorCommand(), Actor.Terminal);
        var startPublication = engine.Commit();
        var operation = Assert.Single(startPublication.View.Operations.Active);
        Assert.Equal("backdoor", operation.Type);
        Assert.Equal(1, operation.Threads);

        TestGame.RunSteps(engine, TestGame.StepsFor(started.Duration));
        var publication = engine.Commit();
        var completed = Assert.IsType<BackdoorCompleted>(Assert.Single(publication.Events));
        Assert.Equal("foodnstuff", completed.TargetHostname);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("foodnstuff"));
        Assert.NotNull(details);
        Assert.True(details.HasBackdoor);

        var repeated = engine.ExecuteCommand(new BackdoorCommand(), Actor.Terminal);
        Assert.False(repeated.IsSuccess);
        Assert.Equal("backdoor-already-installed", repeated.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        TestGame.ExecuteSuccess(engine, new HomeCommand(), Actor.Terminal);
        engine.Commit();
        var direct = TestGame.ExecuteSuccess(engine, new ConnectCommand("foodnstuff"), Actor.Terminal);
        Assert.Equal("foodnstuff", direct);
    }

    [Fact]
    public void GameSnapshot_RoundTripsProgramsAndServerRootPortBackdoorState()
    {
        var setup = WithServer(
            TestSetup.Starter with { RandomSeed = 0 },
            "kiosk-04",
            server => server with { StartingRootAccess = true });
        var original = CreateAtKiosk(setup);
        BuyBruteSsh(original);
        SetHackingLevel(original, 5);
        TestGame.ExecuteSuccess(original, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        var backdoor = TestGame.ExecuteSuccess(original, new BackdoorCommand(), Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, TestGame.StepsFor(backdoor.Duration));
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(15, snapshot.Version);
        Assert.Equal([GameContent.BruteSshProgramId], snapshot.Programs.Owned);
        var savedKiosk = snapshot.Servers.Single(server => server.Hostname == "kiosk-04");
        Assert.Equal([ServerPort.Ssh], savedKiosk.OpenPorts);
        Assert.True(savedKiosk.HasRootAccess);
        Assert.True(savedKiosk.HasBackdoor);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.True(Assert.Single(restored.ExecuteQuery(new GetProgramCatalogQuery()).Offers).IsOwned);
        var details = restored.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"));
        Assert.NotNull(details);
        Assert.Equal([ServerPort.Ssh], details.OpenPorts);
        Assert.True(details.HasRootAccess);
        Assert.True(details.HasBackdoor);
        Assert.Empty(restored.Commit().Events);
        var openAgain = restored.ExecuteCommand(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.Equal("port-already-open", openAgain.RejectionCode);
        var backdoorAgain = restored.ExecuteCommand(new BackdoorCommand(), Actor.Terminal);
        Assert.Equal("backdoor-already-installed", backdoorAgain.RejectionCode);
    }

    public static TheoryData<string> InvalidSnapshotCases => new()
    {
        "missing-programs",
        "missing-program-owned",
        "blank-program",
        "unknown-program",
        "duplicate-program",
        "missing-open-ports",
        "unknown-open-port",
        "unsupported-open-port",
        "duplicate-open-port",
        "backdoor-without-root",
        "money-above-maximum",
        "security-below-minimum",
        "security-above-maximum"
    };

    [Theory]
    [MemberData(nameof(InvalidSnapshotCases))]
    public void GameSnapshot_InvalidNetworkOrProgramState_IsRejected(string caseName)
    {
        var setup = WithServer(
            TestSetup.Starter with { RandomSeed = 0 },
            "kiosk-04",
            server => server with { StartingRootAccess = true });
        var engine = CreateAtKiosk(setup);
        BuyBruteSsh(engine);
        TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var invalid = caseName switch
        {
            "missing-programs" => snapshot with { Programs = null! },
            "missing-program-owned" => snapshot with { Programs = new SnapshotPrograms(default) },
            "blank-program" => snapshot with { Programs = new SnapshotPrograms([" "]) },
            "unknown-program" => snapshot with { Programs = new SnapshotPrograms(["unknown"]) },
            "duplicate-program" => snapshot with
            {
                Programs = new SnapshotPrograms([GameContent.BruteSshProgramId, GameContent.BruteSshProgramId])
            },
            "missing-open-ports" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with { OpenPorts = default })
            },
            "unknown-open-port" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with
                {
                    OpenPorts = [(ServerPort)99]
                })
            },
            "unsupported-open-port" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with
                {
                    OpenPorts = [ServerPort.Ftp]
                })
            },
            "duplicate-open-port" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with
                {
                    OpenPorts = [ServerPort.Ssh, ServerPort.Ssh]
                })
            },
            "backdoor-without-root" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with
                {
                    HasRootAccess = false,
                    HasBackdoor = true
                })
            },
            "money-above-maximum" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with { Money = 120_000.01m })
            },
            "security-below-minimum" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with { Security = 1.99d })
            },
            "security-above-maximum" => snapshot with
            {
                Servers = UpdateServer(snapshot.Servers, "kiosk-04", server => server with { Security = 100.01d })
            },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid, setup));
    }

    [Fact]
    public void GameSnapshot_VersionSix_IsRejectedAsUnsupported()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 6 }, TestSetup.Starter));
    }

    [Fact]
    public void Prestige_CarriesPurchasedProgramsAndResetsServerPortRootAndBackdoorState()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.ActionNuke],
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 2_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(TestGame.ResolveSetup(setup));
        BuyBruteSsh(engine);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(
                GameContent.TestLabFactionId,
                FactionWorkKind.Hacking,
                ActivityMode.Background),
            Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("kiosk-04"), Actor.Terminal);
        SetHackingLevel(engine, 5);
        TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new NukeCommand(), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Contains(publication.Events, gameEvent => gameEvent is PrestigeCompleted);
        Assert.True(Assert.Single(engine.ExecuteQuery(new GetProgramCatalogQuery()).Offers).IsOwned);

        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("kiosk-04"), Actor.Terminal);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("kiosk-04"));
        Assert.NotNull(details);
        Assert.Empty(details.OpenPorts);
        Assert.False(details.HasRootAccess);
        Assert.False(details.HasBackdoor);
        Assert.Equal(60_000m, details.Money);
        Assert.Equal(5d, details.Security);
        Assert.Equal([GameContent.BruteSshProgramId], engine.ExecuteQuery(new GetSaveSnapshotQuery()).Programs.Owned);
        var openAgain = TestGame.ExecuteSuccess(engine, new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal);
        Assert.Equal(1, openAgain.OpenedPorts);
    }

    private static ImmutableArray<SnapshotServer> UpdateServer(
        ImmutableArray<SnapshotServer> servers,
        string hostname,
        Func<SnapshotServer, SnapshotServer> update) =>
        [
            .. servers.Select(server =>
                string.Equals(server.Hostname, hostname, StringComparison.OrdinalIgnoreCase)
                    ? update(server)
                    : server)
        ];

    private sealed record UnsupportedProgramEffect : ProgramEffect;
}

