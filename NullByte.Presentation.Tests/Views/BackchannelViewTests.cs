using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;
using NullByte.Presentation.Interfaces.Enhanced.Views.Backchannel;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class BackchannelViewTests
{
    private static FactionsPageViewModel CreateFactionsPage(out List<IDisposable> disposables)
    {
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetFactionsQuery => BackchannelTestData.Factions(
                    BackchannelTestData.Faction(
                        "member",
                        "Member",
                        joined: true,
                        workKinds: [FactionWorkKind.Hacking, FactionWorkKind.Field],
                        requirements:
                        [
                            BackchannelTestData.Requirement(RequirementKind.Skill, "Hacking", "3", "5", false)
                        ])),
                GetAugmentationCatalogQuery => BackchannelTestData.Catalog(
                    offers:
                    [
                        BackchannelTestData.Offer(
                            "member-offer",
                            sellerFactionId: "member",
                            sellerFactionIds: ["member"])
                    ]),
                _ => throw new NotSupportedException(query.GetType().Name)
            }
        };
        game.Publish(BackchannelTestData.View(
            0m,
            [UnlockIds.FactionsInspect, UnlockIds.FactionsManage, UnlockIds.AugmentationsInspect]));
        var session = new GameSession(game);
        var dispatcher = new ImmediateDispatcher();
        var activity = new ActivityPresenter(session, dispatcher);
        var page = new FactionsPageViewModel(session, activity, dispatcher, _ => Task.FromResult(true));
        page.ActivateAsync().GetAwaiter().GetResult();
        disposables = [page, activity, session];
        return page;
    }

    private static AugmentationsPageViewModel CreateAugmentationsPage(out List<IDisposable> disposables)
    {
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetFactionsQuery => BackchannelTestData.Factions(
                    BackchannelTestData.Faction("alpha", "Alpha", joined: true, reputation: 100d)),
                GetAugmentationCatalogQuery => BackchannelTestData.Catalog(
                    offers:
                    [
                        BackchannelTestData.Offer(
                            "offer",
                            sellerFactionId: "alpha",
                            sellerFactionIds: ["alpha"]),
                        BackchannelTestData.Offer(
                            "repeat",
                            sellerFactionId: "",
                            sellerFactionIds: [],
                            repeatable: true,
                            availability: NullByte.Core.Gameplay.Augmentations.AugmentationAvailability.NeedsFactionMembership)
                    ],
                    queued: ["offer"],
                    installedAfter: [("offer", 1)],
                    favorBefore: [("alpha", 1d)],
                    favorAfter: [("alpha", 2d)]),
                _ => throw new NotSupportedException(query.GetType().Name)
            }
        };
        game.Publish(BackchannelTestData.View(
            500m,
            [
                UnlockIds.FactionsInspect,
                UnlockIds.AugmentationsInspect,
                UnlockIds.AugmentationsPurchase,
                UnlockIds.PrestigeInstall
            ]));
        var session = new GameSession(game);
        var dispatcher = new ImmediateDispatcher();
        var page = new AugmentationsPageViewModel(session, dispatcher, new FakeScriptSuspender(), _ => Task.FromResult(true));
        page.ActivateAsync().GetAwaiter().GetResult();
        disposables = [page, session];
        return page;
    }

    [Fact]
    public void FactionsPageView_At1200x800_RendersWithoutHorizontalOverflow()
    {
        StaTestRunner.Run(() =>
        {
            var page = CreateFactionsPage(out var disposables);
            try
            {
                var view = new FactionsPageView { DataContext = page };
                LayoutAtMinimumWindow(view);

                Assert.True(view.ActualWidth > 0d);
                Assert.True(view.ActualHeight > 0d);
                var broker = Assert.IsType<Button>(view.FindName("OpenBrokerButton"));
                Assert.True(broker.ActualWidth > 0d);
                Assert.True(broker.ActualWidth <= view.ActualWidth + 0.5d);
                Assert.Equal("Open broker", AutomationProperties.GetName(broker));
                Assert.True(broker.Focusable);
                var workButton = VisualButtons(view)
                    .Single(button => AutomationProperties.GetName(button) == "Run hacking work");
                Assert.Same(page.ToggleWorkCommand, workButton.Command);
                Assert.True(workButton.IsEnabled);
                Assert.True(workButton.Focusable);
                var texts = VisualTexts(view).ToArray();
                Assert.Contains(ChannelContent.DefaultHandshake, texts);
                Assert.Contains("✗ Hacking: 3 / 5 — Unmet", texts);
                Assert.Contains("Member", texts);
                Assert.Contains("# Member", texts);
            }
            finally
            {
                foreach (var disposable in disposables)
                    disposable.Dispose();
            }
        });
    }

    [Fact]
    public void AugmentationsPageView_At1200x800_RendersWithoutHorizontalOverflow()
    {
        StaTestRunner.Run(() =>
        {
            var page = CreateAugmentationsPage(out var disposables);
            try
            {
                var view = new AugmentationsPageView { DataContext = page };
                LayoutAtMinimumWindow(view);

                Assert.True(view.ActualWidth > 0d);
                Assert.True(view.ActualHeight > 0d);
                var install = Assert.IsType<Button>(view.FindName("InstallButton"));
                Assert.True(install.ActualWidth > 0d);
                Assert.True(install.ActualWidth <= view.ActualWidth + 0.5d);
                Assert.Equal("Release and install", AutomationProperties.GetName(install));
                Assert.True(install.Focusable);
            }
            finally
            {
                foreach (var disposable in disposables)
                    disposable.Dispose();
            }
        });
    }

    private static IEnumerable<string> VisualTexts(DependencyObject parent)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is TextBlock { Text: { Length: > 0 } text })
                yield return text;
            foreach (var nested in VisualTexts(child))
                yield return nested;
        }
    }

    private static IEnumerable<Button> VisualButtons(DependencyObject parent)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is Button button)
                yield return button;
            foreach (var nested in VisualButtons(child))
                yield return nested;
        }
    }

    private static void LayoutAtMinimumWindow(UIElement view)
    {
        var host = new Grid { Width = 1200, Height = 800 };
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        var content = new Border { Padding = new Thickness(16), Child = view };
        Grid.SetColumn(content, 1);
        host.Children.Add(content);
        host.Measure(new Size(1200, 800));
        host.Arrange(new Rect(0, 0, 1200, 800));
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }
}
