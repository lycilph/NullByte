using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Interfaces.Enhanced.Views.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class CrimePageViewTests
{
    private static ActivityCatalogQueryResult Catalog() =>
        new(
            [
                new FacilityQueryResult("iron-gym", "Iron Gym", FacilityKind.Gym, 1d, 1m),
                new FacilityQueryResult("rothman-university", "Rothman University", FacilityKind.University, 1d, 1m)
            ],
            [
                new CourseQueryResult(
                    "dexterity",
                    "Dexterity",
                    FacilityKind.Gym,
                    10m,
                    [],
                    [
                        new CourseOfferQueryResult(
                            "iron-gym",
                            10m,
                            ImmutableDictionary<string, double>.Empty.Add("dexterity", 1d))
                    ])
            ],
            [],
            [
                new CrimeQueryResult(
                    "alpha",
                    "Alpha Job",
                    "A test crime.",
                    TimeSpan.FromSeconds(10),
                    0.5d,
                    1000m,
                    ImmutableDictionary<string, double>.Empty.Add("dexterity", 10d),
                    ImmutableDictionary<string, double>.Empty.Add("dexterity", 2d),
                    ImmutableDictionary<string, double>.Empty.Add("dexterity", 1d))
            ]);

    private static PlayerView Player() =>
        new(
            1000m,
            "home",
            "home",
            string.Empty,
            14,
            500d,
            0d,
            600d,
            Skills: [new SkillView("dexterity", 15, 30d, 0d, 60d)]);

    private static ActivityView CrimeActivity(TimeSpan elapsed, decimal earned = 0m, int attempts = 0, int successes = 0) =>
        TestActivity.View(
            new ActivityTarget.Crime("alpha"),
            new ActivityLabelView("Alpha Job", string.Empty),
            ActivityMode.Focused,
            elapsed,
            moneyEarned: earned,
            attempts: attempts,
            successes: successes);

    private static (FakeGame Game, CrimePageViewModel Page, List<IDisposable> Disposables) Create()
    {
        var game = new FakeGame
        {
            QueryHandler = query => query is GetActivityCatalogQuery
                ? Catalog()
                : throw new NotSupportedException()
        };
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime]));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new CrimePageViewModel(session, activity, new ImmediateDispatcher());
        page.ActivateAsync().GetAwaiter().GetResult();
        return (game, page, [page, activity, session]);
    }

    private static void Layout(FrameworkElement host)
    {
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    [Fact]
    public void CrimePageView_ActionWeakSpotAndAttemptStateUsePageCommands()
    {
        StaTestRunner.Run(() =>
        {
            var (game, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new CrimePageView { DataContext = page };
            var host = new Grid { Width = 720, Height = 700 };
            host.Children.Add(view);
            host.Measure(new Size(720, 700));
            host.Arrange(new Rect(0, 0, 720, 700));
            Layout(host);

            var action = Assert.IsType<Button>(view.FindName("CrimeActionButton"));
            Assert.Same(page.ToggleCrimeCommand, action.Command);
            Assert.Equal("Start job", AutomationProperties.GetName(action));
            Assert.True(action.Focusable);

            var weakSpotButton = Assert.IsType<Button>(view.FindName("WeakSpotButton"));
            Assert.Same(page.UseWeakSpotCommand, weakSpotButton.Command);
            Assert.Equal("Train Dexterity", AutomationProperties.GetName(weakSpotButton));
            var weakSpotPanel = Assert.IsType<Border>(view.FindName("CrimeWeakSpotPanel"));
            Assert.Equal(Visibility.Visible, weakSpotPanel.Visibility);

            var attemptPanel = Assert.IsType<StackPanel>(view.FindName("CrimeAttemptPanel"));
            Assert.Equal(Visibility.Collapsed, attemptPanel.Visibility);

            game.Publish(FakeGame.CreateView(
                player: Player(),
                unlocked: [UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime],
                activity: CrimeActivity(TimeSpan.FromSeconds(4), 250m, attempts: 1, successes: 1)));
            Layout(host);

            Assert.Equal("Abort job", AutomationProperties.GetName(action));
            Assert.Equal(Visibility.Visible, attemptPanel.Visibility);
            var progress = Assert.IsType<ProgressBar>(view.FindName("CrimeAttemptProgress"));
            Assert.Equal(0.4d, progress.Value, 6);
        });
    }

    [Fact]
    public void CrimePageView_At1200x800_DoesNotClipHorizontally()
    {
        StaTestRunner.Run(() =>
        {
            var (_, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new CrimePageView { DataContext = page };
            var host = new Grid { Width = 1200, Height = 800 };
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            var content = new Border { Padding = new Thickness(16), Child = view };
            Grid.SetColumn(content, 1);
            host.Children.Add(content);

            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            Assert.True(view.ActualWidth > 0d);
            Assert.True(view.ActualHeight > 0d);
            Assert.InRange(content.ActualWidth, 680d, 740d);
            var action = Assert.IsType<Button>(view.FindName("CrimeActionButton"));
            Assert.True(action.ActualWidth > 0d);
            Assert.True(action.ActualHeight > 0d);
        });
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
