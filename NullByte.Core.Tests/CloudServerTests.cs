using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class CloudServerTests
{
    private static readonly ServerId HomeId = TestSetup.HomeId;

    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    private static GameEngine CreateFundedEngine(decimal money, GameSetup? setup = null)
    {
        var engine = TestGame.CreateEngine(setup ?? TestSetup.Starter);
        if (money > 0m)
        {
            ExecuteSuccess(engine, new EarnMoneyCommand(money), Actor.Terminal);
            engine.Commit();
        }

        return engine;
    }

    private static ServerId Purchase(
        GameEngine engine,
        string hostname = "my-cloud",
        int ramGb = 8,
        decimal? expectedCost = null)
    {
        var result = ExecuteSuccess(
            engine,
            new PurchaseCloudServerCommand(hostname, ramGb),
            Actor.Terminal);
        if (expectedCost is { } cost)
            Assert.Equal(cost, result.Cost);
        engine.Commit();
        return result.ServerId;
    }

    [Fact]
    public void CloudServerFormulas_TiersAndCosts_MatchLegacyCurves()
    {
        Assert.Equal([8, 16, 32, 64, 128, 256], CloudServerFormulas.RamTiers);

        Assert.True(CloudServerFormulas.TryCalculatePurchaseCost(0, 8, TestBalance.Default, out var tier8));
        Assert.Equal(100_000m, tier8);
        Assert.True(CloudServerFormulas.TryCalculatePurchaseCost(0, 16, TestBalance.Default, out var tier16));
        Assert.Equal(150_000m, tier16);
        Assert.True(CloudServerFormulas.TryCalculatePurchaseCost(0, 32, TestBalance.Default, out var tier32));
        Assert.Equal(250_000m, tier32);
        Assert.True(CloudServerFormulas.TryCalculatePurchaseCost(1, 8, TestBalance.Default, out var second));
        Assert.Equal(200_000m, second);
        Assert.True(CloudServerFormulas.TryCalculatePurchaseCost(2, 8, TestBalance.Default, out var third));
        Assert.Equal(400_000m, third);

        Assert.Equal(50_000m, CloudServerFormulas.CalculateNextUpgradeCost(8, TestBalance.Default));
        Assert.Equal(100_000m, CloudServerFormulas.CalculateNextUpgradeCost(16, TestBalance.Default));
        Assert.Equal(800_000m, CloudServerFormulas.CalculateNextUpgradeCost(128, TestBalance.Default));
        Assert.Null(CloudServerFormulas.CalculateNextUpgradeCost(256, TestBalance.Default));
        Assert.Equal(16, CloudServerFormulas.GetNextRamGb(8));
        Assert.Null(CloudServerFormulas.GetNextRamGb(256));
    }

    [Fact]
    public void CloudServerFormulas_InvalidConfiguration_ReportsUnrepresentableCosts()
    {
        Assert.False(CloudServerFormulas.IsSupportedRam(0));
        Assert.False(CloudServerFormulas.IsSupportedRam(12));
        Assert.False(CloudServerFormulas.TryCalculatePurchaseCost(0, 12, TestBalance.Default, out _));
        Assert.False(CloudServerFormulas.TryCalculatePurchaseCost(
            0,
            8,
            TestBalance.Default with { CloudServerBaseCost = 1e30 },
            out _));

        var overflowing = TestBalance.Default with { CloudServerBaseCost = double.MaxValue, CloudServerCostGrowth = 2d };
        Assert.False(CloudServerFormulas.TryCalculatePurchaseCost(1, 8, overflowing, out _));
        Assert.Null(CloudServerFormulas.CalculateNextUpgradeCost(
            8,
            TestBalance.Default with { CloudServerRamUpgradeBaseCost = double.MaxValue }));
        Assert.False(CloudServerFormulas.TryCalculatePurchaseCost(
            0,
            16,
            TestBalance.Default with { CloudServerRamUpgradeBaseCost = double.MaxValue, CloudServerRamUpgradeCostGrowth = 2d },
            out _));
    }

    [Theory]
    [InlineData(8, 100_000)]
    [InlineData(16, 150_000)]
    [InlineData(32, 250_000)]
    [InlineData(64, 450_000)]
    [InlineData(128, 850_000)]
    [InlineData(256, 1_650_000)]
    public void PurchaseCloudServerCommand_EveryTier_ChargesCreatesAndEmitsOnlyPurchased(int ramGb, decimal expectedCost)
    {
        var engine = CreateFundedEngine(expectedCost);
        var moneyBefore = engine.ExecuteQuery(new GetMoneyQuery());

        var result = ExecuteSuccess(
            engine,
            new PurchaseCloudServerCommand("  my-cloud  ", ramGb),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.ServerId.IsValid);
        Assert.NotEqual(Guid.Empty, result.ServerId.Value);
        Assert.Equal(result.ServerId.Value.ToString("D"), result.ServerId.ToString());
        Assert.Equal("my-cloud", result.Hostname);
        Assert.Equal(ramGb, result.RamGb);
        Assert.Equal(expectedCost, result.Cost);
        Assert.Equal(moneyBefore - expectedCost, publication.View.Player.Money);

        var completed = Assert.IsType<CloudServerPurchased>(Assert.Single(publication.Events));
        Assert.Equal(result.ServerId, completed.ServerId);
        Assert.Equal("my-cloud", completed.Hostname);
        Assert.Equal(ramGb, completed.RamGb);
        Assert.Equal(expectedCost, completed.Cost);

        var details = engine.ExecuteQuery(new GetServerDetailsQuery("my-cloud"));
        Assert.NotNull(details);
        Assert.Equal("my-cloud", details!.Hostname);
        Assert.Equal(0m, details.Money);
        Assert.Equal(0m, details.MaximumMoney);
        Assert.Equal(1d, details.Security);
        Assert.Equal(1d, details.MinimumSecurity);
        Assert.Equal(1d, details.BaseDifficulty);
        Assert.Equal(1, details.RequiredHackingLevel);
        Assert.Equal(0d, details.GrowthParameter);
        Assert.Equal(ramGb, details.RamGb);
        Assert.True(details.HasRootAccess);
        Assert.False(details.HasBackdoor);
        Assert.Empty(details.SupportedPorts);
        Assert.Empty(details.OpenPorts);
        Assert.Equal(0, details.RequiredPorts);
        Assert.False(details.IsCurrent);
        Assert.Equal(["home"], details.ConnectedDiscoveredServers);

        var listing = engine.ExecuteQuery(new GetDirectoryListingQuery("my-cloud", ""));
        Assert.NotNull(listing);
        Assert.Empty(listing!.Entries);
        Assert.True(engine.Current.Player.CurrentServer == "home");
        Assert.Equal(2, engine.Current.Player.DiscoveredServerCount);

        var cloud = engine.ExecuteQuery(new GetCloudServersQuery());
        Assert.Equal(1, cloud.ServerCount);
        var server = Assert.Single(cloud.Servers);
        Assert.Equal(result.ServerId, server.ServerId);
        Assert.Equal("my-cloud", server.Hostname);
        Assert.Equal(ramGb, server.RamGb);
        Assert.Equal(ramGb == 256 ? null : (int?)(ramGb * 2), server.NextRamGb);
        Assert.Equal(
            CloudServerFormulas.CalculateNextUpgradeCost(ramGb, TestBalance.Default),
            server.NextUpgradeCost);

        var view = publication.View.CloudServers;
        Assert.NotNull(view);
        Assert.Equal(1, view!.ServerCount);
        Assert.Equal(5, view.MaximumCount);
        Assert.Equal(
            cloud.Servers.Select(server => (server.ServerId, server.Hostname, server.RamGb, server.NextRamGb, server.NextUpgradeCost)),
            view.Servers.Select(server => (server.ServerId, server.Hostname, server.RamGb, server.NextRamGb, server.NextUpgradeCost)));
        Assert.Equal(cloud.PurchaseCosts.ToArray(), view.PurchaseCosts.ToArray());
    }

    [Fact]
    public void PurchaseCloudServerCommand_InvalidInputs_RejectInOrderWithoutMutation()
    {
        var engine = CreateFundedEngine(500_000m);
        var before = engine.Current;

        Assert.Equal(
            "cloud-hostname-required",
            engine.ExecuteCommand(new PurchaseCloudServerCommand("  ", 8), Actor.Terminal).RejectionCode);
        Assert.Equal(
            "cloud-ram-unsupported",
            engine.ExecuteCommand(new PurchaseCloudServerCommand("cloud", 12), Actor.Terminal).RejectionCode);
        Assert.Equal(
            "cloud-ram-unsupported",
            engine.ExecuteCommand(new PurchaseCloudServerCommand("N00DLES", 12), Actor.Terminal).RejectionCode);
        Assert.Equal(
            "cloud-hostname-duplicate",
            engine.ExecuteCommand(new PurchaseCloudServerCommand("N00DLES", 8), Actor.Terminal).RejectionCode);
        var publication = engine.Commit();

        Assert.Empty(publication.Events);
        Assert.Equal(before.Player, publication.View.Player);
        Assert.Equal(0, engine.ExecuteQuery(new GetCloudServersQuery()).ServerCount);
    }

    [Fact]
    public void PurchaseCloudServerCommand_DuplicateCloudHostnameAndInsufficientFunds_RejectWithoutMutation()
    {
        var engine = CreateFundedEngine(100_000m);
        Purchase(engine, "my-cloud", 8, 100_000m);
        var moneyAfter = engine.ExecuteQuery(new GetMoneyQuery());

        var duplicate = engine.ExecuteCommand(new PurchaseCloudServerCommand("My-Cloud", 8), Actor.Terminal);
        var broke = engine.ExecuteCommand(new PurchaseCloudServerCommand("other", 8), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("cloud-hostname-duplicate", duplicate.RejectionCode);
        Assert.Equal("insufficient-funds", broke.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(moneyAfter, engine.ExecuteQuery(new GetMoneyQuery()));
        Assert.Equal(1, engine.ExecuteQuery(new GetCloudServersQuery()).ServerCount);
    }

    [Fact]
    public void PurchaseCloudServerCommand_AtLimit_RejectsAndQueryCostsBecomeUnavailable()
    {
        var setup = TestSetup.Starter with { Balance = TestBalance.Default with { CloudServerMaxCount = 1 } };
        var engine = CreateFundedEngine(500_000m, setup);
        Purchase(engine, "first", 8, 100_000m);
        var moneyAfter = engine.ExecuteQuery(new GetMoneyQuery());
        var query = engine.ExecuteQuery(new GetCloudServersQuery());
        Assert.Equal(1, query.ServerCount);
        Assert.Equal(1, query.MaximumCount);
        Assert.All(query.PurchaseCosts, cost => Assert.Null(cost));

        var rejected = engine.ExecuteCommand(new PurchaseCloudServerCommand("second", 8), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("cloud-limit-reached", rejected.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(moneyAfter, engine.ExecuteQuery(new GetMoneyQuery()));
        Assert.Single(query.Servers);
    }

    [Fact]
    public void PurchaseCloudServerCommand_OutOfRangeCost_RejectsAndQueryCostsAreNull()
    {
        var setup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with { CloudServerBaseCost = 1e30 }
        };
        var engine = CreateFundedEngine(1_000_000m, setup);
        var query = engine.ExecuteQuery(new GetCloudServersQuery());
        Assert.All(query.PurchaseCosts, cost => Assert.Null(cost));

        var result = engine.ExecuteCommand(new PurchaseCloudServerCommand("cloud", 8), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("cloud-cost-out-of-range", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(1_000_000m, engine.ExecuteQuery(new GetMoneyQuery()));
        Assert.Equal(0, engine.ExecuteQuery(new GetCloudServersQuery()).ServerCount);
    }

    [Fact]
    public void UpgradeCloudServerCommand_NextTier_ChargesPreservesStateAndEmitsEvent()
    {
        var engine = CreateFundedEngine(2_000_000m, TestGame.WithRemoteConnect(TestSetup.Starter));
        var serverId = Purchase(engine, "my-cloud", 8, 100_000m);
        ExecuteSuccess(engine, new ConnectCommand("my-cloud"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("note.txt", "keep"), Actor.Terminal);
        ExecuteSuccess(engine, new MakeDirectoryCommand("dir"), Actor.Terminal);
        engine.Commit();
        var moneyBefore = engine.ExecuteQuery(new GetMoneyQuery());
        var profileBefore = engine.ExecuteQuery(new GetPlayerProfileQuery());

        var result = ExecuteSuccess(engine, new UpgradeCloudServerCommand(serverId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal(serverId, result.ServerId);
        Assert.Equal("my-cloud", result.Hostname);
        Assert.Equal(16, result.RamGb);
        Assert.Equal(50_000m, result.Cost);
        Assert.Equal(moneyBefore - 50_000m, publication.View.Player.Money);

        var upgraded = Assert.IsType<CloudServerUpgraded>(Assert.Single(publication.Events));
        Assert.Equal(serverId, upgraded.ServerId);
        Assert.Equal("my-cloud", upgraded.Hostname);
        Assert.Equal(8, upgraded.PreviousRamGb);
        Assert.Equal(16, upgraded.RamGb);
        Assert.Equal(50_000m, upgraded.Cost);

        var cloud = Assert.Single(engine.ExecuteQuery(new GetCloudServersQuery()).Servers);
        Assert.Equal(serverId, cloud.ServerId);
        Assert.Equal(16, cloud.RamGb);
        Assert.Equal(32, cloud.NextRamGb);
        Assert.Equal(100_000m, cloud.NextUpgradeCost);
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("my-cloud"));
        Assert.Equal(16, details!.RamGb);
        Assert.True(details.HasRootAccess);
        Assert.False(details.HasBackdoor);
        Assert.Empty(details.OpenPorts);
        Assert.True(engine.ExecuteQuery(new GetFileContentQuery("my-cloud", "note.txt")) is { Content: "keep" });
        Assert.NotNull(engine.ExecuteQuery(new GetDirectoryListingQuery("my-cloud", "dir")));
        var profileAfter = engine.ExecuteQuery(new GetPlayerProfileQuery());
        Assert.Equal(profileBefore.CurrentServer, profileAfter.CurrentServer);
        Assert.Equal(profileBefore.DiscoveredServers.ToArray(), profileAfter.DiscoveredServers.ToArray());
        Assert.Equal(["home"], details.ConnectedDiscoveredServers);
    }

    [Fact]
    public void UpgradeCloudServerCommand_Rejections_DoNotMutate()
    {
        var engine = CreateFundedEngine(2_000_000m);
        var serverId = Purchase(engine, "my-cloud", 256, 1_650_000m);
        var moneyBefore = engine.ExecuteQuery(new GetMoneyQuery());

        var unknown = engine.ExecuteCommand(new UpgradeCloudServerCommand(TestSetup.MissingId), Actor.Terminal);
        var nonCloud = engine.ExecuteCommand(new UpgradeCloudServerCommand(HomeId), Actor.Terminal);
        var maxed = engine.ExecuteCommand(new UpgradeCloudServerCommand(serverId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("cloud-server-not-found", unknown.RejectionCode);
        Assert.Equal("cloud-server-not-found", nonCloud.RejectionCode);
        Assert.Equal("cloud-ram-maxed", maxed.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(moneyBefore, engine.ExecuteQuery(new GetMoneyQuery()));
        Assert.Equal(256, Assert.Single(engine.ExecuteQuery(new GetCloudServersQuery()).Servers).RamGb);
    }

    [Fact]
    public void UpgradeCloudServerCommand_OutOfRangeAndUnaffordable_RejectWithoutMutation()
    {
        var outOfRangeSetup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with { CloudServerRamUpgradeBaseCost = 1e30 }
        };
        var outOfRangeEngine = CreateFundedEngine(100_000m, outOfRangeSetup);
        var outOfRangeId = Purchase(outOfRangeEngine, "cloud", 8, 100_000m);
        var outOfRangeMoney = outOfRangeEngine.ExecuteQuery(new GetMoneyQuery());
        Assert.Null(Assert.Single(outOfRangeEngine.ExecuteQuery(new GetCloudServersQuery()).Servers).NextUpgradeCost);

        var outOfRange = outOfRangeEngine.ExecuteCommand(new UpgradeCloudServerCommand(outOfRangeId), Actor.Terminal);
        var outOfRangePublication = outOfRangeEngine.Commit();
        Assert.Equal("cloud-cost-out-of-range", outOfRange.RejectionCode);
        Assert.Empty(outOfRangePublication.Events);
        Assert.Equal(outOfRangeMoney, outOfRangeEngine.ExecuteQuery(new GetMoneyQuery()));

        var brokeEngine = CreateFundedEngine(100_000m);
        var brokeId = Purchase(brokeEngine, "cloud", 8, 100_000m);
        var broke = brokeEngine.ExecuteCommand(new UpgradeCloudServerCommand(brokeId), Actor.Terminal);
        var brokePublication = brokeEngine.Commit();
        Assert.Equal("insufficient-funds", broke.RejectionCode);
        Assert.Empty(brokePublication.Events);
        Assert.Equal(0m, brokeEngine.ExecuteQuery(new GetMoneyQuery()));
        Assert.Equal(8, Assert.Single(brokeEngine.ExecuteQuery(new GetCloudServersQuery()).Servers).RamGb);
    }

    [Fact]
    public void RenameCloudServerCommand_PreservesIdentityFilesDiscoveryConnectionsAndCaseOnlyChanges()
    {
        var engine = CreateFundedEngine(2_000_000m, TestGame.WithRemoteConnect(TestSetup.Starter));
        var serverId = Purchase(engine, "my-cloud", 8, 100_000m);
        ExecuteSuccess(engine, new ConnectCommand("my-cloud"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("inside.txt", "data"), Actor.Terminal);
        engine.Commit();
        var discoveredBefore = engine.ExecuteQuery(new GetPlayerProfileQuery()).DiscoveredServers.ToArray();

        var renamed = ExecuteSuccess(
            engine,
            new RenameCloudServerCommand(serverId, "  renamed-cloud  "),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal(serverId, renamed.ServerId);
        Assert.Equal("renamed-cloud", renamed.Hostname);
        Assert.Equal(8, renamed.RamGb);
        Assert.Equal(0m, renamed.Cost);
        var renamedEvent = Assert.IsType<CloudServerRenamed>(Assert.Single(publication.Events));
        Assert.Equal(serverId, renamedEvent.ServerId);
        Assert.Equal("renamed-cloud", renamedEvent.Hostname);
        Assert.Equal("my-cloud", renamedEvent.PreviousHostname);

        Assert.Null(engine.ExecuteQuery(new GetServerDetailsQuery("my-cloud")));
        var details = engine.ExecuteQuery(new GetServerDetailsQuery("renamed-cloud"));
        Assert.NotNull(details);
        Assert.True(details!.IsCurrent);
        Assert.Equal(["home"], details.ConnectedDiscoveredServers);
        Assert.Equal("renamed-cloud", engine.Current.Player.CurrentServer);
        Assert.True(engine.ExecuteQuery(new GetFileContentQuery("renamed-cloud", "inside.txt")) is { Content: "data" });
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("my-cloud", "inside.txt")));
        Assert.Equal(["home", "my-cloud"], discoveredBefore);
        Assert.Equal(
            ["home", "renamed-cloud"],
            engine.ExecuteQuery(new GetPlayerProfileQuery()).DiscoveredServers.ToArray());
        var cloud = Assert.Single(engine.ExecuteQuery(new GetCloudServersQuery()).Servers);
        Assert.Equal(serverId, cloud.ServerId);
        Assert.Equal("renamed-cloud", cloud.Hostname);

        var caseOnly = ExecuteSuccess(
            engine,
            new RenameCloudServerCommand(serverId, "RENAMED-CLOUD"),
            Actor.Terminal);
        var casePublication = engine.Commit();
        Assert.Equal(serverId, caseOnly.ServerId);
        Assert.Equal("RENAMED-CLOUD", caseOnly.Hostname);
        Assert.Equal("RENAMED-CLOUD", Assert.IsType<CloudServerRenamed>(Assert.Single(casePublication.Events)).Hostname);
        Assert.Equal("RENAMED-CLOUD", engine.Current.Player.CurrentServer);
    }

    [Fact]
    public void RenameCloudServerCommand_Rejections_DoNotMutate()
    {
        var engine = CreateFundedEngine(2_000_000m);
        var firstId = Purchase(engine, "first", 8, 100_000m);
        Purchase(engine, "second", 8, 200_000m);

        var unknown = engine.ExecuteCommand(new RenameCloudServerCommand(TestSetup.MissingId, "new"), Actor.Terminal);
        var nonCloud = engine.ExecuteCommand(new RenameCloudServerCommand(HomeId, "new"), Actor.Terminal);
        var blank = engine.ExecuteCommand(new RenameCloudServerCommand(firstId, "  "), Actor.Terminal);
        var duplicateAuthored = engine.ExecuteCommand(new RenameCloudServerCommand(firstId, "N00DLES"), Actor.Terminal);
        var duplicateCloud = engine.ExecuteCommand(new RenameCloudServerCommand(firstId, "Second"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("cloud-server-not-found", unknown.RejectionCode);
        Assert.Equal("cloud-server-not-found", nonCloud.RejectionCode);
        Assert.Equal("cloud-hostname-required", blank.RejectionCode);
        Assert.Equal("cloud-hostname-duplicate", duplicateAuthored.RejectionCode);
        Assert.Equal("cloud-hostname-duplicate", duplicateCloud.RejectionCode);
        Assert.Empty(publication.Events);
        var cloud = engine.ExecuteQuery(new GetCloudServersQuery());
        Assert.Equal(["first", "second"], cloud.Servers.Select(server => server.Hostname));
    }

    [Fact]
    public void RenameCloudServerCommand_ActiveOperationAndViewResolveRenamedHostname()
    {
        var engine = CreateFundedEngine(2_000_000m);
        var serverId = Purchase(engine, "my-cloud", 8, 100_000m);
        var analyze = ExecuteSuccess(engine, new AnalyzeCommand("my-cloud"), Actor.Terminal);
        engine.Commit();
        var operationBefore = Assert.Single(engine.Current.Operations.Active);
        Assert.Equal("my-cloud", operationBefore.TargetHostname);

        ExecuteSuccess(engine, new RenameCloudServerCommand(serverId, "renamed"), Actor.Terminal);
        var renamedPublication = engine.Commit();
        Assert.Equal("renamed", Assert.Single(renamedPublication.View.Operations.Active).TargetHostname);

        for (var step = 0; step < 40; step++)
            TestGame.RunSteps(engine, 1);
        var completedPublication = engine.Commit();

        var completed = Assert.Single(completedPublication.Events.OfType<AnalyzeCompleted>());
        Assert.Equal(analyze.OperationId, completed.OperationId);
        Assert.Equal("renamed", completed.Result.Hostname);
    }

    [Fact]
    public void GetCloudServersQuery_OrdersByHostnameAndReportsTierCosts()
    {
        var engine = CreateFundedEngine(5_000_000m);
        Purchase(engine, "zeta", 8, 100_000m);
        Purchase(engine, "Alpha", 16, 250_000m); // 200,000 base + 50,000 upgrade
        Purchase(engine, "beta", 256, 1_950_000m); // count 2: base 400,000 + tier steps

        var query = engine.ExecuteQuery(new GetCloudServersQuery());

        Assert.Equal(3, query.ServerCount);
        Assert.Equal(5, query.MaximumCount);
        Assert.Equal([8, 16, 32, 64, 128, 256], query.RamTiers);
        Assert.Equal(
            new decimal?[] { 800_000m, 850_000m, 950_000m, 1_150_000m, 1_550_000m, 2_350_000m },
            query.PurchaseCosts.ToArray());
        Assert.Equal(["Alpha", "beta", "zeta"], query.Servers.Select(server => server.Hostname));
        Assert.Equal([16, 256, 8], query.Servers.Select(server => server.RamGb));
        Assert.Equal(new int?[] { 32, null, 16 }, query.Servers.Select(server => server.NextRamGb));
        Assert.Equal(
            new decimal?[] { 100_000m, null, 50_000m },
            query.Servers.Select(server => server.NextUpgradeCost));

        var view = engine.Current.CloudServers;
        Assert.NotNull(view);
        Assert.Equal(
            query.Servers.Select(server => (server.ServerId, server.Hostname, server.RamGb, server.NextRamGb, server.NextUpgradeCost)),
            view!.Servers.Select(server => (server.ServerId, server.Hostname, server.RamGb, server.NextRamGb, server.NextUpgradeCost)));
        Assert.Equal(query.PurchaseCosts.ToArray(), view.PurchaseCosts.ToArray());
    }

    [Fact]
    public void SaveSnapshot_RoundTripsCloudServersByIdentityAndRestoresAutomaticConnection()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with { RandomSeed = 42 });
        var engine = CreateFundedEngine(3_000_000m, setup);
        var firstId = Purchase(engine, "first-cloud", 8, 100_000m);
        var secondId = Purchase(engine, "second-cloud", 16, 250_000m);
        ExecuteSuccess(engine, new UpgradeCloudServerCommand(firstId), Actor.Terminal);
        ExecuteSuccess(engine, new RenameCloudServerCommand(secondId, "renamed-cloud"), Actor.Terminal);
        ExecuteSuccess(engine, new ConnectCommand("first-cloud"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("cloud.txt", "cloud data"), Actor.Terminal);
        ExecuteSuccess(engine, new MakeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(13, snapshot.Version);
        Assert.Contains(snapshot.Servers, server => server.ServerId == firstId && server.IsCloudServer && server.RamGb == 16d);
        Assert.Contains(snapshot.Servers, server => server.ServerId == secondId && server.Hostname == "renamed-cloud" && server.RamGb == 16d);
        Assert.Contains(snapshot.Files, file => file.ServerId == firstId && file.Path == "cloud.txt");
        Assert.Contains(snapshot.Directories, directory => directory.ServerId == firstId && directory.Path == "notes");
        Assert.Contains(firstId, snapshot.Player.DiscoveredServers);
        Assert.Equal(firstId, snapshot.Player.CurrentServerId);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        var events = restored.Commit().Events;

        Assert.Empty(events);
        var cloud = restored.ExecuteQuery(new GetCloudServersQuery());
        Assert.Equal(2, cloud.ServerCount);
        Assert.Equal(["first-cloud", "renamed-cloud"], cloud.Servers.Select(server => server.Hostname));
        Assert.Equal(firstId, cloud.Servers[0].ServerId);
        Assert.Equal(16, cloud.Servers[0].RamGb);
        Assert.Equal(secondId, cloud.Servers[1].ServerId);
        Assert.True(restored.ExecuteQuery(new GetFileContentQuery("first-cloud", "cloud.txt")) is { Content: "cloud data" });
        Assert.NotNull(restored.ExecuteQuery(new GetDirectoryListingQuery("first-cloud", "notes")));
        Assert.Equal("first-cloud", restored.Current.Player.CurrentServer);
        var restoredDetails = restored.ExecuteQuery(new GetServerDetailsQuery("renamed-cloud"));
        Assert.NotNull(restoredDetails);
        Assert.Equal(["home"], restoredDetails!.ConnectedDiscoveredServers);
        Assert.Equal(
            engine.ExecuteQuery(new GetPlayerProfileQuery()).DiscoveredServers.ToArray(),
            restored.ExecuteQuery(new GetPlayerProfileQuery()).DiscoveredServers.ToArray());
    }

    [Fact]
    public void GameSnapshot_Validation_RejectsMalformedCloudRecordsAndUnknownReferences()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with { RandomSeed = 42 });
        var engine = CreateFundedEngine(3_000_000m, setup);
        var cloudId = Purchase(engine, "cloud", 8, 100_000m);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var cloudRecord = snapshot.Servers.Single(server => server.ServerId == cloudId);

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with { Servers = default }, setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = snapshot.Servers.Add(snapshot.Servers[0])
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { ServerId = default })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { Hostname = "home" })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { ServerId = HomeId })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, HomeId, home => home with { IsCloudServer = true })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { RamGb = 12d })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { Money = 10m })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { Security = 2d })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { HasRootAccess = false })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, cloudId, cloud => cloud with { HasBackdoor = true })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(
                    snapshot.Servers,
                    cloudId,
                    cloud => cloud with { OpenPorts = ImmutableArray.Create(ServerPort.Ssh) })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Servers = ReplaceServer(snapshot.Servers, HomeId, home => home with { RamGb = 4d })
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Files = snapshot.Files.Add(new SnapshotFile(TestSetup.MissingId, "x.txt", "x"))
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Directories = snapshot.Directories.Add(new SnapshotDirectory(TestSetup.MissingId, "dir"))
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Player = snapshot.Player with { CurrentServerId = TestSetup.MissingId }
            },
            setup));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Player = snapshot.Player with
                {
                    DiscoveredServers = snapshot.Player.DiscoveredServers.Add(TestSetup.MissingId)
                }
            },
            setup));

        var limitedSetup = setup with
        {
            Balance = TestBalance.Default with { CloudServerMaxCount = 0 }
        };
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(snapshot, limitedSetup));
    }

    [Fact]
    public void InstallAugmentationsCommand_Prestige_DropsCloudServersFilesConnectionsAndDiscovery()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with
        {
            RandomSeed = 42,
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        });
        var engine = CreateFundedEngine(5_000_000m, setup);
        Purchase(engine, "my-cloud", 8, 100_000m);
        ExecuteSuccess(engine, new ConnectCommand("my-cloud"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("cloud.txt", "cloud data"), Actor.Terminal);
        engine.Commit();
        ExecuteSuccess(engine, new HomeCommand(), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("home.txt", "home data"), Actor.Terminal);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(engine, new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        engine.Commit();

        ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        var cloud = engine.ExecuteQuery(new GetCloudServersQuery());
        Assert.Equal(0, cloud.ServerCount);
        Assert.Empty(cloud.Servers);
        Assert.Null(engine.ExecuteQuery(new GetServerDetailsQuery("my-cloud")));
        Assert.False(engine.ExecuteQuery(new GetServerDetailsQuery("home")) is null);
        Assert.True(engine.ExecuteQuery(new GetFileContentQuery("home", "home.txt")) is { Content: "home data" });
        Assert.Equal("home", engine.Current.Player.CurrentServer);
        Assert.Equal(1, engine.Current.Player.DiscoveredServerCount);
        Assert.Contains(publication.Events, gameEvent => gameEvent is PrestigeCompleted);
        var profile = engine.ExecuteQuery(new GetPlayerProfileQuery());
        Assert.Equal(["home"], profile.DiscoveredServers);
    }

    private static ImmutableArray<SnapshotServer> ReplaceServer(
        ImmutableArray<SnapshotServer> servers,
        ServerId serverId,
        Func<SnapshotServer, SnapshotServer> edit) =>
        servers
            .Select(server => server.ServerId == serverId ? edit(server) : server)
            .ToImmutableArray();
}

