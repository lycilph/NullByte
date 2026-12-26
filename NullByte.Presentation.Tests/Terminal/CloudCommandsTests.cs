using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Economy;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class CloudCommandsTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static async Task FundAsync(TerminalTestHost host, decimal amount)
    {
        var result = await host.Game.SendAsync(new EarnMoneyCommand(amount), Actor.Terminal, TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

    private static async Task<IReadOnlyList<string>> CandidatesAsync(
        TerminalTestHost host,
        string command,
        int argumentIndex,
        params string[] preceding)
    {
        var descriptor = host.Catalog.FindAvailable(command);
        Assert.NotNull(descriptor);
        return await descriptor.GetArgumentCandidatesAsync(
            host.Context,
            preceding,
            argumentIndex,
            string.Empty,
            TestCancellation);
    }

    [Fact]
    public async Task ExecuteAsync_List_ShowsCountTierCostsAndEmptyOwnedListWithoutUnlockGate()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: false);

        var entries = await host.Terminal.ExecuteAsync("cloud", TestCancellation);

        Assert.Equal(
            [
                "Cloud servers: 0/5",
                "  8 GB: $100,000",
                "  16 GB: $150,000",
                "  32 GB: $250,000",
                "  64 GB: $450,000",
                "  128 GB: $850,000",
                "  256 GB: $1,650,000",
                "Owned cloud servers:",
                "  none"
            ],
            entries.Select(entry => entry.Text));
    }

    [Fact]
    public async Task ExecuteAsync_BuyUpgradeRenameAndList_FlowThroughCoreAsTerminal()
    {
        using var host = TerminalTestHost.Create();
        await FundAsync(host, 3_000_000m);

        var bought = await host.Terminal.ExecuteAsync("cloud buy my-cloud 16", TestCancellation);
        Assert.Equal(
            "Purchased cloud server my-cloud (16 GB) for $150,000.",
            Assert.Single(bought).Text);
        Assert.Equal(TerminalEntryKind.Output, bought[0].Kind);
        var cloud = await host.Game.QueryAsync(new GetCloudServersQuery(), TestCancellation);
        var server = Assert.Single(cloud.Servers);
        Assert.Equal("my-cloud", server.Hostname);
        Assert.Equal(16, server.RamGb);

        var upgraded = await host.Terminal.ExecuteAsync("cloud upgrade MY-CLOUD", TestCancellation);
        Assert.Equal(
            "Upgraded cloud server my-cloud to 32 GB for $100,000.",
            Assert.Single(upgraded).Text);

        var renamed = await host.Terminal.ExecuteAsync("cloud rename my-cloud renamed", TestCancellation);
        Assert.Equal("Renamed cloud server to renamed.", Assert.Single(renamed).Text);

        var listed = await host.Terminal.ExecuteAsync("cloud", TestCancellation);
        Assert.Contains(listed, entry => entry.Text == "Cloud servers: 1/5");
        Assert.Contains(listed, entry => entry.Text == "  8 GB: $200,000");
        Assert.Contains(listed, entry => entry.Text == "  renamed (32 GB) - upgrade to 64 GB: $200,000");
    }

    [Fact]
    public async Task ExecuteAsync_BuyUnsupportedAndDuplicate_ReportsCoreRejections()
    {
        using var host = TerminalTestHost.Create();

        var unsupported = await host.Terminal.ExecuteAsync("cloud buy cloud 12", TestCancellation);
        var duplicate = await host.Terminal.ExecuteAsync("cloud buy home 8", TestCancellation);
        var broke = await host.Terminal.ExecuteAsync("cloud buy cloud 8", TestCancellation);

        Assert.Equal(TerminalEntryKind.Error, Assert.Single(unsupported).Kind);
        Assert.Contains("Cloud server RAM must be one of", unsupported[0].Text, StringComparison.Ordinal);
        Assert.Equal("Hostname 'home' is already in use.", Assert.Single(duplicate).Text);
        Assert.Equal(TerminalEntryKind.Error, duplicate[0].Kind);
        Assert.Contains("costs $100,000", Assert.Single(broke).Text, StringComparison.Ordinal);
        Assert.Empty((await host.Game.QueryAsync(new GetCloudServersQuery(), TestCancellation)).Servers);
    }

    [Fact]
    public async Task ExecuteAsync_BuyBadArityOrTierText_ReportsUsageError()
    {
        using var host = TerminalTestHost.Create();

        var missingTier = await host.Terminal.ExecuteAsync("cloud buy cloud", TestCancellation);
        var badTier = await host.Terminal.ExecuteAsync("cloud buy cloud greedy", TestCancellation);

        Assert.Equal("Usage: cloud buy <hostname> <ramGb>", Assert.Single(missingTier).Text);
        Assert.Equal("Unsupported cloud server RAM tier 'greedy'.", Assert.Single(badTier).Text);
        Assert.Equal(TerminalEntryKind.Error, badTier[0].Kind);
    }

    [Fact]
    public async Task ExecuteAsync_UpgradeAndRenameRejectUnknownNonCloudAndMaxedTargets()
    {
        using var host = TerminalTestHost.Create();
        await FundAsync(host, 3_000_000m);
        await host.Terminal.ExecuteAsync("cloud buy alpha 256", TestCancellation);

        var unknown = await host.Terminal.ExecuteAsync("cloud upgrade missing", TestCancellation);
        var authored = await host.Terminal.ExecuteAsync("cloud upgrade home", TestCancellation);
        var maxed = await host.Terminal.ExecuteAsync("cloud upgrade alpha", TestCancellation);
        var renameUnknown = await host.Terminal.ExecuteAsync("cloud rename missing beta", TestCancellation);
        var renameBlank = await host.Terminal.ExecuteAsync("cloud rename alpha \"\"", TestCancellation);

        Assert.Equal("Cloud server 'missing' was not found.", Assert.Single(unknown).Text);
        Assert.Equal("Cloud server 'home' was not found.", Assert.Single(authored).Text);
        Assert.Equal("Cloud server 'alpha' is already at maximum RAM.", Assert.Single(maxed).Text);
        Assert.Equal("Cloud server 'missing' was not found.", Assert.Single(renameUnknown).Text);
        Assert.Equal("A cloud server hostname is required.", Assert.Single(renameBlank).Text);
        Assert.All([unknown, authored, maxed, renameUnknown, renameBlank], entries =>
            Assert.Equal(TerminalEntryKind.Error, Assert.Single(entries).Kind));
    }

    [Fact]
    public async Task ExecuteAsync_RenameDuplicate_ReportsCoreRejection()
    {
        using var host = TerminalTestHost.Create();
        await FundAsync(host, 500_000m);
        await host.Terminal.ExecuteAsync("cloud buy first 8", TestCancellation);
        await host.Terminal.ExecuteAsync("cloud buy second 8", TestCancellation);

        var duplicate = await host.Terminal.ExecuteAsync("cloud rename first SECOND", TestCancellation);

        Assert.Equal("Hostname 'SECOND' is already in use.", Assert.Single(duplicate).Text);
        Assert.Equal(TerminalEntryKind.Error, duplicate[0].Kind);
        var view = await host.Game.QueryAsync(new GetCloudServersQuery(), TestCancellation);
        Assert.Equal(["first", "second"], view.Servers.Select(server => server.Hostname));
    }

    [Fact]
    public async Task ExecuteAsync_ListAtLimit_ReportsLimitReachedAndMaxed()
    {
        using var host = TerminalTestHost.Create(
            setup: TestSetup.Starter with
            {
                Balance = TestSetup.Starter.Balance with { CloudServerMaxCount = 1 }
            });
        await FundAsync(host, 3_000_000m);
        await host.Terminal.ExecuteAsync("cloud buy only 256", TestCancellation);

        var listed = await host.Terminal.ExecuteAsync("cloud", TestCancellation);

        Assert.Contains(listed, entry => entry.Text == "Cloud servers: 1/1");
        Assert.Contains(listed, entry => entry.Text == "  8 GB: limit reached");
        Assert.Contains(listed, entry => entry.Text == "  256 GB: limit reached");
        Assert.Contains(listed, entry => entry.Text == "  only (256 GB) - maxed");
    }

    [Fact]
    public async Task Completion_OffersSubcommandsOwnedHostnamesAndTiersAtCorrectPositions()
    {
        using var host = TerminalTestHost.Create();
        await FundAsync(host, 1_000_000m);
        await host.Terminal.ExecuteAsync("cloud buy zeta 8", TestCancellation);
        await host.Terminal.ExecuteAsync("cloud buy alpha 8", TestCancellation);

        Assert.Equal(["buy", "rename", "upgrade"], await CandidatesAsync(host, "cloud", 0));
        Assert.Empty(await CandidatesAsync(host, "cloud", 1, "buy"));
        Assert.Equal(
            ["128", "16", "256", "32", "64", "8"],
            await CandidatesAsync(host, "cloud", 2, "buy", "my-cloud"));
        Assert.Equal(["alpha", "zeta"], await CandidatesAsync(host, "cloud", 1, "upgrade"));
        Assert.Equal(["alpha", "zeta"], await CandidatesAsync(host, "cloud", 1, "rename"));
        Assert.Empty(await CandidatesAsync(host, "cloud", 2, "rename", "alpha"));
    }
}
