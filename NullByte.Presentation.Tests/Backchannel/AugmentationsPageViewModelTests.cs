using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Backchannel;

public sealed class AugmentationsPageViewModelTests
{
    private static readonly string[] AllUnlocks =
    [
        UnlockIds.FactionsInspect,
        UnlockIds.AugmentationsInspect,
        UnlockIds.AugmentationsPurchase,
        UnlockIds.PrestigeInstall
    ];

    private static (FakeGame Game, AugmentationsPageViewModel Page, List<IDisposable> Disposables, Func<int> QueryCount)
        Create(
            AugmentationCatalogQueryResult catalog,
            FactionsQueryResult factions,
            decimal money = 1000m,
            string[]? unlocks = null,
            FakeScriptSuspender? suspender = null,
            Func<string?, Task<bool>>? joinFaction = null,
            Action<FakeGame>? configure = null)
    {
        var game = new FakeGame();
        var queryCount = 0;
        game.QueryHandler = query =>
        {
            queryCount++;
            return query switch
            {
                GetAugmentationCatalogQuery => catalog,
                GetFactionsQuery => factions,
                _ => throw new NotSupportedException(query.GetType().Name)
            };
        };
        configure?.Invoke(game);
        var unlocked = unlocks ?? AllUnlocks;
        game.Publish(BackchannelTestData.View(money, unlocked));
        var session = new GameSession(game);
        var dispatcher = new ImmediateDispatcher();
        var page = new AugmentationsPageViewModel(session, dispatcher, suspender, joinFaction);
        return (game, page, [page, session], () => queryCount);
    }

    private static FactionsQueryResult Sellers() => BackchannelTestData.Factions(
        BackchannelTestData.Faction("alpha", "Alpha", joined: true, reputation: 100d),
        BackchannelTestData.Faction("beta", "Beta", joined: true, reputation: 50d),
        BackchannelTestData.Faction("gamma", "Gamma"));

    private static AugmentationCatalogQueryResult GroupingCatalog() => BackchannelTestData.Catalog(
        offers:
        [
            BackchannelTestData.Offer(
                "multi",
                sellerFactionId: "alpha",
                sellerFactionIds: ["alpha", "beta"],
                price: 100m,
                reputationRequired: 50d),
            BackchannelTestData.Offer(
                "shared-gamma",
                sellerFactionId: "alpha",
                sellerFactionIds: ["alpha", "gamma"],
                price: 100m),
            BackchannelTestData.Offer(
                "alpha-owned",
                sellerFactionId: "alpha",
                sellerFactionIds: ["alpha"],
                availability: AugmentationAvailability.AlreadyOwned,
                queuedCount: 1),
            BackchannelTestData.Offer(
                "gamma-only",
                sellerFactionId: "gamma",
                sellerFactionIds: ["gamma"],
                price: 200m,
                availability: AugmentationAvailability.NeedsFactionMembership),
            BackchannelTestData.Offer(
                "repeat",
                sellerFactionId: "alpha",
                sellerFactionIds: [],
                price: 150m,
                repeatable: true,
                availability: AugmentationAvailability.NeedsMoney)
        ]);

    [Fact]
    public async Task ActivateAsync_GroupsJoinedAnyAndOtherContactsAndBuysFromSelectedSeller()
    {
        var joined = new List<string?>();
        var (game, page, disposables, _) = Create(
            GroupingCatalog(),
            Sellers(),
            joinFaction: factionId =>
            {
                joined.Add(factionId);
                return Task.FromResult(true);
            });
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["Alpha", "Beta"], page.JoinedGroups.Select(group => group.Title));
        Assert.Equal(["multi", "shared-gamma", "alpha-owned"], page.JoinedGroups[0].Offers.Select(offer => offer.Id));
        Assert.Equal(["multi"], page.JoinedGroups[1].Offers.Select(offer => offer.Id));
        Assert.Equal("Gamma", Assert.Single(page.OtherGroups).Title);
        Assert.Equal(["gamma-only"], page.OtherGroups[0].Offers.Select(offer => offer.Id));
        Assert.Equal(["repeat"], page.AnyFactionGroup!.Offers.Select(offer => offer.Id));
        Assert.Equal(3, page.JoinedGroups[0].OfferCount);
        Assert.True(page.HasOtherContacts);
        Assert.True(page.HasAnyFactionGroup);
        Assert.Equal("alpha", page.SelectedGroup?.SellerId);
        Assert.Equal(3, page.Offers.Count);
        Assert.Equal("In escrow", page.Offers.Single(offer => offer.Id == "alpha-owned").StateText);
        Assert.False(page.Offers.Single(offer => offer.Id == "alpha-owned").CanBuy);

        var gammaOffer = page.OtherGroups[0].Offers.Single();
        Assert.Equal("Join Gamma", gammaOffer.StateText);
        Assert.True(gammaOffer.HasJoinLink);
        Assert.True(gammaOffer.CanLink);
        Assert.False(gammaOffer.CanBuy);
        await page.JoinFactionCommand.ExecuteAsync(gammaOffer);
        Assert.Equal(["gamma"], joined);

        page.SelectGroupCommand.Execute(page.JoinedGroups[1]);
        var betaOffer = Assert.Single(page.Offers);
        Assert.True(betaOffer.CanBuy);
        Assert.Equal("Available", betaOffer.StateText);
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<AugmentationPurchaseResult>.Success(
                new AugmentationPurchaseResult("multi", "beta", 100m)));
        await page.BuyCommand.ExecuteAsync(betaOffer);
        var purchase = Assert.IsType<PurchaseAugmentationCommand>(game.SentCommands[^1].Command);
        Assert.Equal("multi", purchase.AugmentationId);
        Assert.Equal("beta", purchase.FactionId);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);

        page.SelectGroupCommand.Execute(page.AnyFactionGroup);
        var repeatOffer = Assert.Single(page.Offers);
        Assert.True(repeatOffer.CanBuy);
        Assert.Equal("Available", repeatOffer.StateText);
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<AugmentationPurchaseResult>.Success(
                new AugmentationPurchaseResult("repeat", "alpha", 150m)));
        await page.BuyCommand.ExecuteAsync(repeatOffer);
        var repeatPurchase = Assert.IsType<PurchaseAugmentationCommand>(game.SentCommands[^1].Command);
        Assert.Null(repeatPurchase.FactionId);
    }

    [Fact]
    public async Task ApplyView_ReconcilesMoneyShortfallWithoutReload()
    {
        var (game, page, disposables, queryCount) = Create(GroupingCatalog(), Sellers(), money: 1000m);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var queriesAfterActivation = queryCount();
        page.SelectGroupCommand.Execute(page.AnyFactionGroup);
        var repeat = Assert.Single(page.Offers);
        Assert.True(repeat.CanBuy);

        game.Publish(BackchannelTestData.View(50m, AllUnlocks));

        Assert.Equal("$100 short", repeat.StateText);
        Assert.False(repeat.CanBuy);
        Assert.Equal(queriesAfterActivation, queryCount());

        game.Publish(BackchannelTestData.View(1000m, AllUnlocks));
        Assert.Equal("Available", repeat.StateText);
        Assert.True(repeat.CanBuy);
    }

    [Fact]
    public async Task ActivateAsync_RepeatableWithoutJoinedFaction_ShowsJoinAnyFaction()
    {
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("alpha", "Alpha"));
        var catalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "repeat",
                    sellerFactionId: "",
                    sellerFactionIds: [],
                    repeatable: true,
                    availability: AugmentationAvailability.NeedsFactionMembership)
            ]);
        string? joinedTarget = "unset";
        var (_, page, disposables, _) = Create(
            catalog,
            factions,
            joinFaction: target =>
            {
                joinedTarget = target;
                return Task.FromResult(true);
            });
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Empty(page.JoinedGroups);
        Assert.Empty(page.OtherGroups);
        Assert.Equal("any", page.SelectedGroup?.Key);
        var offer = Assert.Single(page.Offers);
        Assert.Equal("Join any faction", offer.StateText);
        Assert.True(offer.HasJoinLink);
        Assert.True(offer.CanLink);
        await page.JoinFactionCommand.ExecuteAsync(offer);
        Assert.Equal(string.Empty, joinedTarget);
    }

    [Fact]
    public async Task ApplyView_WithoutFactionsUnlock_DisablesJoinLinkWithReason()
    {
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("gamma", "Gamma"));
        var catalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "gamma-only",
                    sellerFactionId: "gamma",
                    sellerFactionIds: ["gamma"],
                    availability: AugmentationAvailability.NeedsFactionMembership)
            ]);
        var unlocks = new[] { UnlockIds.AugmentationsInspect };
        var (game, page, disposables, _) = Create(
            catalog,
            factions,
            unlocks: unlocks,
            joinFaction: _ => Task.FromResult(true));
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        var offer = page.Offers.Single();
        Assert.False(offer.CanLink);
        Assert.Contains("Factions", offer.JoinHint);

        game.Publish(BackchannelTestData.View(1000m, [UnlockIds.AugmentationsInspect, UnlockIds.FactionsInspect]));
        Assert.True(offer.CanLink);
        Assert.Equal(string.Empty, offer.JoinHint);
    }

    [Fact]
    public void EffectFormatting_AllModifiers_HaveExplicitReadableLabelsAndBotnetCostFormatsAsCostChange()
    {
        foreach (var modifier in Enum.GetValues<AugmentationModifier>())
        {
            var label = AugmentationEffectFormatting.Label(modifier);
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.NotEqual(modifier.ToString(), label);
            Assert.Contains(label, AugmentationEffectFormatting.Format(modifier, 1.25d));
        }

        Assert.Equal(
            "botnet cost −10%",
            AugmentationEffectFormatting.Format(AugmentationModifier.BotnetCost, 0.9d));
        Assert.Equal(
            "botnet cost +20%",
            AugmentationEffectFormatting.Format(AugmentationModifier.BotnetCost, 1.2d));
        Assert.Contains("×1.1", AugmentationEffectFormatting.Format(AugmentationModifier.HackingMoney, 1.1d));
        Assert.False(string.IsNullOrWhiteSpace(AugmentationEffectFormatting.Format((AugmentationModifier)999, 1.1d)));
    }

    [Fact]
    public async Task InstallFlow_CancelDoesNotSuspendAndConfirmRechecksThenSuspendsBeforeSending()
    {
        var events = new List<string>();
        var suspender = new FakeScriptSuspender(events);
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("alpha", "Alpha", joined: true, reputation: 5d));
        var catalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "aug-one",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned,
                    installedLevel: 1),
                BackchannelTestData.Offer(
                    "aug-two",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned,
                    queuedCount: 1)
            ],
            queued: ["aug-two"],
            installed: [("aug-one", 1)],
            installCount: 2,
            favorBefore: [("alpha", 1d)],
            favorAfter: [("alpha", 2d)],
            installedAfter: [("aug-one", 1), ("aug-two", 1)]);
        var (game, page, disposables, _) = Create(catalog, factions, suspender: suspender);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Assert.Equal("1 queued · 1 installed · 2 installations", page.SummaryText);
        Assert.Equal("aug-two", Assert.Single(page.QueuedItems));
        Assert.Equal("aug-one", Assert.Single(page.Installed).Name);
        Assert.Equal(2, page.InstallLevels.Count);
        var favor = Assert.Single(page.FavorPreview);
        Assert.Equal(("Alpha", "1", "2"), (favor.FactionName, favor.BeforeText, favor.AfterText));
        Assert.True(page.CanInstall);

        page.StartInstallCommand.Execute(null);
        Assert.True(page.IsInstallConfirming);
        page.CancelInstallCommand.Execute(null);
        Assert.False(page.IsInstallConfirming);
        Assert.Equal(0, suspender.Calls);
        Assert.Empty(game.SentCommands);

        page.StartInstallCommand.Execute(null);
        game.SendHandler = (_, _) =>
        {
            events.Add("send");
            return Task.FromResult<object?>(CommandResult<AugmentationInstallResult>.Success(
                new AugmentationInstallResult(["aug-two"], 3)));
        };
        await page.ConfirmInstallCommand.ExecuteAsync(null);

        Assert.Equal(["suspend", "send"], events);
        var install = Assert.IsType<InstallAugmentationsCommand>(Assert.Single(game.SentCommands, item => item.Command is InstallAugmentationsCommand).Command);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);
        Assert.False(page.IsInstallConfirming);
        Assert.False(page.IsBusy);
        Assert.Equal(string.Empty, page.Status);
    }

    [Fact]
    public async Task ConfirmInstall_WhenQueueEmptiesAtRecheck_DoesNotSuspendOrSend()
    {
        var suspender = new FakeScriptSuspender();
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("alpha", "Alpha", joined: true, reputation: 5d));
        var queuedCatalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "aug",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned,
                    queuedCount: 1)
            ],
            queued: ["aug"]);
        var emptyCatalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "aug",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned)
            ]);
        var currentCatalog = queuedCatalog;
        var (game, page, disposables, _) = Create(
            queuedCatalog,
            factions,
            unlocks: AllUnlocks,
            suspender: suspender,
            configure: game =>
            {
                game.SendHandler = (_, _) => throw new InvalidOperationException("Install must not be sent.");
                game.QueryHandler = query => query switch
                {
                    GetAugmentationCatalogQuery => currentCatalog,
                    GetFactionsQuery => factions,
                    _ => throw new NotSupportedException(query.GetType().Name)
                };
            });
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.StartInstallCommand.Execute(null);
        currentCatalog = emptyCatalog;

        await page.ConfirmInstallCommand.ExecuteAsync(null);

        Assert.Equal(0, suspender.Calls);
        Assert.Empty(game.SentCommands);
        Assert.Equal("No augmentations are queued for installation.", page.Status);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task ConfirmInstall_RejectedAfterSuspension_ShowsMessageAndDoesNotResume()
    {
        var events = new List<string>();
        var suspender = new FakeScriptSuspender(events);
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("alpha", "Alpha", joined: true, reputation: 5d));
        var catalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "aug",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned,
                    queuedCount: 1)
            ],
            queued: ["aug"]);
        var (game, page, disposables, _) = Create(catalog, factions, suspender: suspender);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.StartInstallCommand.Execute(null);
        game.SendHandler = (_, _) =>
        {
            events.Add("send");
            return Task.FromResult<object?>(CommandResult<AugmentationInstallResult>.Rejected(
                "install-rejected",
                "Install rejected."));
        };

        await page.ConfirmInstallCommand.ExecuteAsync(null);

        Assert.Equal(["suspend", "send"], events);
        Assert.Equal("Install rejected.", page.Status);
        Assert.False(page.IsInstallConfirming);
        Assert.False(page.IsBusy);
        Assert.Single(game.SentCommands, item => item.Command is InstallAugmentationsCommand);
    }

    [Fact]
    public async Task InstallAvailability_WithoutPrestigeUnlock_DisablesWithReason()
    {
        var factions = BackchannelTestData.Factions(BackchannelTestData.Faction("alpha", "Alpha", joined: true));
        var catalog = BackchannelTestData.Catalog(
            offers:
            [
                BackchannelTestData.Offer(
                    "aug",
                    sellerFactionId: "alpha",
                    sellerFactionIds: ["alpha"],
                    availability: AugmentationAvailability.AlreadyOwned,
                    queuedCount: 1)
            ],
            queued: ["aug"]);
        var (_, page, disposables, _) = Create(
            catalog,
            factions,
            unlocks: [UnlockIds.AugmentationsInspect, UnlockIds.AugmentationsPurchase]);
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.False(page.CanInstall);
        Assert.Contains("prestige.install", page.InstallDisabledReason);
        page.StartInstallCommand.Execute(null);
        Assert.False(page.IsInstallConfirming);
    }

    [Fact]
    public async Task Events_ReloadWhileActiveAndIgnoreInactive()
    {
        var (game, page, disposables, queryCount) = Create(GroupingCatalog(), Sellers());
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var initial = queryCount();

        game.Emit(new AugmentationPurchased("multi", "alpha", 100m));
        await WaitUntilAsync(() => queryCount() > initial);
        var afterPurchase = queryCount();
        Assert.True(afterPurchase > initial);

        game.Emit(new FactionJoined("gamma"));
        await WaitUntilAsync(() => queryCount() > afterPurchase);
        page.Deactivate();
        var afterDeactivate = queryCount();
        game.Emit(new FactionInvited("gamma"));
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
