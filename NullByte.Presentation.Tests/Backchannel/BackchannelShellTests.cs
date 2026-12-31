using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Backchannel;

public sealed class BackchannelShellTests
{
    private static (FakeGame Game, EnhancedShellViewModel Shell, ActivityPresenter Activity, List<IDisposable> Disposables)
        Create(
            FactionsQueryResult? factions = null,
            AugmentationCatalogQueryResult? catalog = null,
            params string[] unlocks)
    {
        var factionResult = factions ?? BackchannelTestData.Factions();
        var catalogResult = catalog ?? BackchannelTestData.Catalog();
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetFactionsQuery => factionResult,
                GetAugmentationCatalogQuery => catalogResult,
                GetActivityCatalogQuery => new ActivityCatalogQueryResult([], [], [], []),
                GetDialogueEntriesQuery => new DialogueEntriesQueryResult([]),
                _ => throw new NotSupportedException(query.GetType().Name)
            }
        };
        game.Publish(FakeGame.CreateView(unlocked: [.. unlocks]));
        var selection = new StubInterfaceSelection(InterfaceKind.Enhanced);
        var session = new GameSession(game);
        var terminal = new TerminalViewModel(
            session,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(session));
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var shell = new EnhancedShellViewModel(
            session,
            terminal,
            activity,
            selection,
            saves: null,
            new ImmediateDispatcher());
        return (game, shell, activity, [shell, terminal, activity, session]);
    }

    private static FactionsQueryResult LinkFactions() => BackchannelTestData.Factions(
        BackchannelTestData.Faction("alpha", "Alpha", joined: true, workKinds: [FactionWorkKind.Hacking]),
        BackchannelTestData.Faction("beta", "Beta"));

    private static AugmentationCatalogQueryResult LinkCatalog() => BackchannelTestData.Catalog(
        offers:
        [
            BackchannelTestData.Offer(
                "alpha-offer",
                sellerFactionId: "alpha",
                sellerFactionIds: ["alpha"]),
            BackchannelTestData.Offer(
                "beta-offer",
                sellerFactionId: "beta",
                sellerFactionIds: ["beta"],
                availability: AugmentationAvailability.NeedsFactionMembership)
        ]);

    [Fact]
    public async Task Navigation_UnlockVisibilityFocusedFactionWorkAndFallback_FollowShellRules()
    {
        var unlocks = new[]
        {
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect
        };
        var (game, shell, activity, disposables) = Create(LinkFactions(), LinkCatalog(), unlocks);
        try
        {
            Assert.True(shell.IsFactionsVisible);
            Assert.True(shell.IsAugmentationsVisible);
            Assert.True(shell.ShowFactionsCommand.CanExecute(null));
            Assert.True(shell.ShowAugmentationsCommand.CanExecute(null));

            await shell.ShowFactionsCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Factions, shell.SelectedPage);
            Assert.True(shell.Factions.IsActive);

            game.Publish(FakeGame.CreateView(
                unlocked: [.. unlocks],
                activity: TestActivity.View(
                    new ActivityTarget.FactionWork("alpha", FactionWorkKind.Hacking),
                    new ActivityLabelView("Alpha", "Hacking"))));
            Assert.Equal(EnhancedPage.Factions, shell.SelectedPage);
            Assert.True(shell.Factions.IsActive);
            Assert.True(shell.ShowFactionsCommand.CanExecute(null));
            Assert.False(shell.ShowAugmentationsCommand.CanExecute(null));
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));

            game.Publish(FakeGame.CreateView(
                unlocked: [.. unlocks],
                activity: TestActivity.View(
                    new ActivityTarget.Study("algorithms", "rothman-university"),
                    new ActivityLabelView("Algorithms", "Rothman University"))));
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.Factions.IsActive);

            await shell.ShowFactionsCommand.ExecuteAsync(null);
            game.Publish(FakeGame.CreateView(unlocked: []));
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.IsFactionsVisible);
            Assert.False(shell.Factions.IsActive);
            Assert.False(shell.ShowFactionsCommand.CanExecute(null));
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task OpenBrokerAndJoinFactionLinks_SelectCorrectChannelAndSellerGroup()
    {
        var unlocks = new[]
        {
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect,
            UnlockIds.AugmentationsPurchase
        };
        var (game, shell, _, disposables) = Create(LinkFactions(), LinkCatalog(), unlocks);
        try
        {
            await shell.ShowFactionsCommand.ExecuteAsync(null);
            Assert.Equal("alpha", shell.Factions.SelectedChannel?.Id);

            await shell.Factions.OpenBrokerCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.Augmentations, shell.SelectedPage);
            Assert.True(shell.Augmentations.IsActive);
            Assert.Equal("alpha", shell.Augmentations.SelectedGroup?.SellerId);
            Assert.False(shell.Factions.IsActive);

            var betaGroup = Assert.Single(shell.Augmentations.OtherGroups);
            var betaOffer = Assert.Single(betaGroup.Offers);
            Assert.True(betaOffer.HasJoinLink);
            Assert.True(betaOffer.CanLink);

            await shell.Augmentations.JoinFactionCommand.ExecuteAsync(betaOffer);

            Assert.Equal(EnhancedPage.Factions, shell.SelectedPage);
            Assert.True(shell.Factions.IsActive);
            Assert.Equal("beta", shell.Factions.SelectedChannel?.Id);
            Assert.False(shell.Augmentations.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task ShellDispose_DisposesBothNewPages()
    {
        var (_, shell, _, disposables) = Create(LinkFactions(), LinkCatalog(), UnlockIds.FactionsInspect);
        try
        {
            await shell.ShowFactionsCommand.ExecuteAsync(null);
            shell.Dispose();
            Assert.False(shell.Factions.IsActive);
            Assert.False(shell.Augmentations.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }
}
