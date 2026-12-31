using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Backchannel;

public sealed class FactionsPageViewModelTests
{
    private static readonly string[] AllUnlocks =
    [
        UnlockIds.FactionsInspect,
        UnlockIds.FactionsManage,
        UnlockIds.AugmentationsInspect
    ];

    private static (FakeGame Game, FactionsPageViewModel Page, List<IDisposable> Disposables, Func<int> QueryCount)
        Create(
            FactionsQueryResult factions,
            AugmentationCatalogQueryResult? catalog = null,
            string[]? unlocks = null,
            Dictionary<string, ChannelScript>? scripts = null,
            Func<string, Task<bool>>? openBroker = null,
            Action<FakeGame>? configure = null)
    {
        var game = new FakeGame();
        var queryCount = 0;
        var augmentations = catalog ?? BackchannelTestData.Catalog();
        game.QueryHandler = query =>
        {
            queryCount++;
            return query switch
            {
                GetFactionsQuery => factions,
                GetAugmentationCatalogQuery => augmentations,
                _ => throw new NotSupportedException(query.GetType().Name)
            };
        };
        configure?.Invoke(game);
        var unlocked = unlocks ?? AllUnlocks;
        game.Publish(BackchannelTestData.View(0m, unlocked));
        var session = new GameSession(game);
        var dispatcher = new ImmediateDispatcher();
        var activity = new ActivityPresenter(session, dispatcher);
        var page = new FactionsPageViewModel(session, activity, dispatcher, openBroker, scripts);
        return (game, page, [page, activity, session], () => queryCount);
    }

    private static FactionsQueryResult StatesFactions() => BackchannelTestData.Factions(
        BackchannelTestData.Faction(
            "member",
            "Member",
            invited: false,
            joined: true,
            reputation: 25.5d,
            favor: 2d,
            workKinds: [FactionWorkKind.Hacking, FactionWorkKind.Field],
            requirements:
            [
                BackchannelTestData.Requirement(RequirementKind.Skill, "Hacking", "4", "3", true),
                BackchannelTestData.Requirement(RequirementKind.Money, "Money", "$0", "$5,000", false)
            ]),
        BackchannelTestData.Faction("invited", "Invited", invited: true, enemies: ["member"]),
        BackchannelTestData.Faction("blocked", "Blocked", invited: true, blocked: true, enemies: ["member"]),
        BackchannelTestData.Faction("sealed", "Sealed"));

    private static AugmentationCatalogQueryResult OfferCatalog() => BackchannelTestData.Catalog(
        offers:
        [
            BackchannelTestData.Offer("member-offer", sellerFactionId: "member", sellerFactionIds: ["member"]),
            BackchannelTestData.Offer(
                "member-owned",
                sellerFactionId: "member",
                sellerFactionIds: ["member"],
                availability: AugmentationAvailability.AlreadyOwned,
                queuedCount: 1),
            BackchannelTestData.Offer(
                "member-repeat",
                sellerFactionId: "member",
                sellerFactionIds: [],
                repeatable: true),
            BackchannelTestData.Offer(
                "sealed-offer",
                sellerFactionId: "sealed",
                sellerFactionIds: ["sealed"],
                availability: AugmentationAvailability.NeedsFactionMembership)
        ]);

    [Fact]
    public async Task ActivateAsync_LoadsChannelStatesHandshakeRequirementsAndOffers()
    {
        var scripts = new Dictionary<string, ChannelScript>(StringComparer.OrdinalIgnoreCase)
        {
            ["member"] = new(["Member gate line"], "Member work line")
        };
        var (_, page, disposables, _) = Create(StatesFactions(), OfferCatalog(), scripts: scripts);
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(4, page.Channels.Count);
        Assert.Equal("member", page.SelectedChannel?.Id);
        var member = page.Channels.Single(channel => channel.Id == "member");
        Assert.Equal(ChannelState.Member, member.State);
        Assert.Equal("Member", member.StateText);
        Assert.Equal("# Member", page.Title);
        Assert.Contains(member.Messages, message => message.Text == "Channel description." && message.Sender == "Member");
        Assert.Contains(member.Messages, message => message.Text == "Member gate line");
        Assert.Contains(member.Messages, message => message.Text == "Joined the channel" && message.IsOwn);
        Assert.Contains(member.Messages, message => message.Text == "Member work line");
        Assert.Equal(2, member.Requirements.Count);
        Assert.Equal("25.5", member.ReputationText);
        Assert.Equal("2", member.FavorText);
        Assert.Equal(["member-offer"], member.Offers.Select(offer => offer.Name));

        var invited = page.Channels.Single(channel => channel.Id == "invited");
        Assert.Equal(ChannelState.Invited, invited.State);
        Assert.Equal("Invitation waiting", invited.StateText);
        Assert.True(invited.ShowJoinButton);
        Assert.True(invited.ShowEnemyWarning);
        Assert.Equal("Joining Invited closes Member.", invited.EnemyWarningText);
        Assert.Contains(invited.Messages, message => message.Text == "Joining Invited closes Member.");
        Assert.Contains(invited.Messages, message => message.Text == ChannelContent.DefaultHandshake);

        var blocked = page.Channels.Single(channel => channel.Id == "blocked");
        Assert.Equal(ChannelState.Closed, blocked.State);
        Assert.Equal("Closed", blocked.StateText);
        Assert.False(blocked.ShowJoinButton);

        var sealedChannel = page.Channels.Single(channel => channel.Id == "sealed");
        Assert.Equal(ChannelState.Sealed, sealedChannel.State);
        Assert.Equal("Sealed", sealedChannel.StateText);
        Assert.True(sealedChannel.CanJoin == false);
    }

    [Fact]
    public async Task WorkButtons_FollowRunningTargetKindsAndShowShiftGain()
    {
        var (game, page, disposables, _) = Create(StatesFactions(), OfferCatalog());
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        var member = page.Channels.Single(channel => channel.Id == "member");
        Assert.Equal(2, member.WorkOptions.Count);
        Assert.All(member.WorkOptions, option => Assert.True(option.IsEnabled));
        Assert.Equal(
            "Run hacking work",
            member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking).Label);

        game.Publish(BackchannelTestData.View(
            0m,
            AllUnlocks,
            TestActivity.View(
                new ActivityTarget.FactionWork("member", FactionWorkKind.Hacking),
                new ActivityLabelView("Member", "Hacking"),
                factionReputationGained: 7.5d)));

        var hacking = member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking);
        var field = member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Field);
        Assert.True(hacking.IsStop);
        Assert.Equal("Stop hacking work", hacking.Label);
        Assert.True(hacking.IsEnabled);
        Assert.False(field.IsStop);
        Assert.False(field.IsEnabled);
        Assert.True(member.ShowShiftGain);
        Assert.Equal("+7.5 this shift", member.ShiftGainText);
        Assert.Contains("Hacking work is running.", page.ContextStatus);

        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        await page.ToggleWorkCommand.ExecuteAsync(hacking);
        Assert.IsType<StopActivityCommand>(game.SentCommands[^1].Command);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);

        game.Publish(BackchannelTestData.View(
            0m,
            AllUnlocks,
            TestActivity.View(
                new ActivityTarget.FactionWork("invited", FactionWorkKind.Hacking),
                new ActivityLabelView("Invited", "Hacking"))));
        Assert.All(member.WorkOptions, option => Assert.False(option.IsEnabled));
        Assert.Contains("running", page.ContextStatus);

        game.Publish(BackchannelTestData.View(0m, AllUnlocks));
        Assert.All(member.WorkOptions, option => Assert.True(option.IsEnabled));
        Assert.False(member.ShowShiftGain);
        var stableHacking = member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking);
        var stableField = member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Field);
        Assert.Equal("Run hacking work", stableHacking.Label);

        game.Publish(BackchannelTestData.View(0m, AllUnlocks));

        Assert.Same(stableHacking, member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking));
        Assert.Same(stableField, member.WorkOptions.Single(option => option.Kind == FactionWorkKind.Field));
    }

    [Fact]
    public async Task JoinOrWork_SubmitsUiCommandsAndMissingManageDisablesActions()
    {
        var (game, page, disposables, _) = Create(StatesFactions(), OfferCatalog());
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectChannelCommand.Execute(page.Channels.Single(channel => channel.Id == "invited"));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<string>.Success("invited"));
        await page.JoinChannelCommand.ExecuteAsync(null);

        var joinCommand = Assert.IsType<JoinFactionCommand>(game.SentCommands[^1].Command);
        Assert.Equal("invited", joinCommand.FactionId);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);

        page.SelectChannelCommand.Execute(page.Channels.Single(channel => channel.Id == "member"));
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<FactionWorkStartResult>.Success(
                new FactionWorkStartResult("member", FactionWorkKind.Hacking, ActivityMode.Focused)));
        await page.ToggleWorkCommand.ExecuteAsync(
            page.SelectedChannel!.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking));

        var startCommand = Assert.IsType<StartFactionWorkCommand>(game.SentCommands[^1].Command);
        Assert.Equal("member", startCommand.FactionId);
        Assert.Equal(FactionWorkKind.Hacking, startCommand.WorkKind);
        Assert.Equal(ActivityMode.Focused, startCommand.Mode);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);

        game.Publish(BackchannelTestData.View(0m, [UnlockIds.FactionsInspect]));
        page.SelectChannelCommand.Execute(page.Channels.Single(channel => channel.Id == "invited"));
        Assert.False(page.Channels.Single(channel => channel.Id == "invited").CanJoin);
        Assert.All(
            page.Channels.Single(channel => channel.Id == "member").WorkOptions,
            option => Assert.False(option.IsEnabled));
        Assert.Contains("factions.manage", page.ContextStatus);
    }

    [Fact]
    public async Task OpenBroker_WhenUnlocked_CallsShellCallbackAndDisablesWithReasonWithoutUnlock()
    {
        string? requested = null;
        var (game, page, disposables, _) = Create(
            StatesFactions(),
            OfferCatalog(),
            openBroker: factionId =>
            {
                requested = factionId;
                return Task.FromResult(true);
            });
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectChannelCommand.Execute(page.Channels.Single(channel => channel.Id == "invited"));
        Assert.True(page.CanOpenBroker);
        Assert.Equal(string.Empty, page.BrokerHint);
        await page.OpenBrokerCommand.ExecuteAsync(null);
        Assert.Equal("invited", requested);

        game.Publish(BackchannelTestData.View(0m, [UnlockIds.FactionsInspect, UnlockIds.FactionsManage]));
        Assert.False(page.CanOpenBroker);
        Assert.Equal("Requires the Augmentations page.", page.BrokerHint);
        Assert.True(page.HasBrokerHint);
    }

    [Fact]
    public async Task Events_ReloadOnlyWhileActive()
    {
        var (game, page, disposables, queryCount) = Create(StatesFactions(), OfferCatalog());
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var initial = queryCount();

        game.Emit(new FactionJoined("invited"));
        await WaitUntilAsync(() => queryCount() > initial);
        var afterJoined = queryCount();
        Assert.True(afterJoined > initial);

        game.Emit(new ActivityStarted(new ActivityTarget.FactionWork("member", FactionWorkKind.Hacking), ActivityMode.Background));
        await WaitUntilAsync(() => queryCount() > afterJoined);
        page.Deactivate();
        var afterDeactivate = queryCount();
        game.Emit(new FactionInvited("sealed"));
        await Task.Yield();
        Assert.Equal(afterDeactivate, queryCount());
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++)
            await Task.Yield();
        Assert.True(condition());
    }

    private sealed class DisposeAll(IEnumerable<IDisposable> disposables) : IDisposable
    {
        public void Dispose()
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }
}
