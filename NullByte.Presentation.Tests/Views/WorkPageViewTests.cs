using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Skills;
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
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class WorkPageViewTests
{
    private static ImmutableDictionary<string, double> Map(params (string Key, double Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static ImmutableDictionary<string, int> Skills(params (string Key, int Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static CompanyRankQueryResult Rank(
        string id,
        string name,
        string careerId,
        double salary,
        double reputation,
        double requiredReputation = 0d,
        ImmutableDictionary<string, int>? requiredSkills = null,
        bool isCurrent = false) =>
        new(
            id,
            name,
            careerId,
            (decimal)salary,
            reputation,
            Map((SkillIds.Hacking, 0.4d), (SkillIds.Charisma, 0.1d)),
            requiredSkills ?? ImmutableDictionary<string, int>.Empty,
            requiredReputation,
            requiredReputation > 0d ? "Requires reputation" : "No additional requirements",
            isCurrent,
            salary,
            reputation,
            Map((SkillIds.Hacking, 85d), (SkillIds.Charisma, 15d)));

    private static ActivityCatalogQueryResult Catalog()
    {
        var software = new CompanyCareerQueryResult(
            "software",
            "Software",
            [
                Rank("intern", "Software Intern", "software", 4d, 0.003d),
                Rank(
                    "junior",
                    "Junior Developer",
                    "software",
                    10d,
                    0.007d,
                    100d,
                    Skills((SkillIds.Hacking, 25)),
                    isCurrent: true),
                Rank(
                    "developer",
                    "Software Developer",
                    "software",
                    25d,
                    0.02d,
                    500d,
                    Skills((SkillIds.Hacking, 75), (SkillIds.Charisma, 10)))
            ]);
        var security = new CompanyCareerQueryResult(
            "security",
            "Security",
            [Rank("trainee", "Security Trainee", "security", 3d, 0.004d)]);
        var pixelworks = new CompanyQueryResult(
            "pixelworks",
            "Pixelworks",
            "Budget software for a city that runs on it.",
            140d,
            true,
            "software",
            "junior",
            [software, security]);
        return new ActivityCatalogQueryResult([], [], [pixelworks], []);
    }

    private static PlayerView Player() =>
        new(
            1000m,
            "home",
            "home",
            string.Empty,
            1,
            0d,
            0d,
            0d,
            0,
            Skills:
            [
                new SkillView(SkillIds.Hacking, 38, 0d, 0d, 100d),
                new SkillView(SkillIds.Charisma, 7, 0d, 0d, 100d)
            ]);

    private static ActivityView WorkActivity() =>
        TestActivity.View(
            new ActivityTarget.CompanyWork("pixelworks", "software", "junior"),
            new ActivityLabelView("Pixelworks", "Software, Junior Developer"),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(102),
            moneyEarned: 1020m,
            companyReputationGained: 0.7d,
            experienceGained: Map((SkillIds.Hacking, 40.8d)));

    private static (FakeGame Game, WorkPageViewModel Page, List<IDisposable> Disposables) Create()
    {
        var game = new FakeGame
        {
            QueryHandler = query => query is GetActivityCatalogQuery
                ? Catalog()
                : throw new NotSupportedException()
        };
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork]));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new WorkPageViewModel(session, activity, new ImmediateDispatcher());
        page.ActivateAsync().GetAwaiter().GetResult();
        return (game, page, [page, activity, session]);
    }

    private static void Layout(FrameworkElement host)
    {
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    private static T FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;
            try
            {
                return FindVisualChild<T>(child);
            }
            catch (InvalidOperationException)
            {
            }
        }
        throw new InvalidOperationException($"No visual child of type {typeof(T).Name} was found.");
    }

    [Fact]
    public void WorkPageView_BindsCompanyCareersRankListActionAndLiveShift()
    {
        StaTestRunner.Run(() =>
        {
            var (game, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new WorkPageView { DataContext = page }.WithTheme();
            var host = new Grid { Width = 720, Height = 700 };
            host.Children.Add(view);
            host.Measure(new Size(720, 700));
            host.Arrange(new Rect(0, 0, 720, 700));
            Layout(host);

            var badge = Assert.IsType<Border>(view.FindName("WorkBadgeCard"));
            Assert.Contains("Pixelworks, employed", AutomationProperties.GetName(badge));
            Assert.Equal(
                Color.FromRgb(0xEA, 0xE3, 0xD0),
                Assert.IsType<SolidColorBrush>(badge.Background).Color);

            var companies = Assert.IsType<ItemsControl>(view.FindName("WorkCompanyList"));
            Assert.Single(companies.Items);
            var companyContainer = companies.ItemContainerGenerator.ContainerFromIndex(0);
            var companyButton = FindVisualChild<Button>(companyContainer);
            Assert.Same(page.SelectCompanyCommand, companyButton.Command);
            Assert.Equal("Pixelworks", AutomationProperties.GetName(companyButton));
            Assert.True(companyButton.Focusable);

            var tabs = Assert.IsType<ItemsControl>(view.FindName("WorkCareerTabs"));
            Assert.Equal(2, tabs.Items.Count);
            var careerButton = FindVisualChild<Button>(tabs.ItemContainerGenerator.ContainerFromIndex(0));
            Assert.Same(page.SelectCareerCommand, careerButton.Command);
            Assert.Equal("Software", AutomationProperties.GetName(careerButton));

            var ranks = Assert.IsType<ItemsControl>(view.FindName("WorkRankList"));
            Assert.Equal(3, ranks.Items.Count);

            var action = Assert.IsType<Button>(view.FindName("WorkActionButton"));
            Assert.Same(page.ToggleWorkCommand, action.Command);
            Assert.Equal("Clock in", AutomationProperties.GetName(action));
            Assert.True(action.Focusable);

            var shiftPanel = Assert.IsType<Border>(view.FindName("WorkShiftPanel"));
            Assert.Equal(Visibility.Collapsed, shiftPanel.Visibility);
            var empty = Assert.IsType<TextBlock>(view.FindName("WorkEmptyState"));
            Assert.Equal(Visibility.Collapsed, empty.Visibility);

            game.Publish(FakeGame.CreateView(
                player: Player(),
                unlocked: [UnlockIds.ActivitiesWork],
                activity: WorkActivity()));
            Layout(host);

            Assert.Equal("Clock out", AutomationProperties.GetName(action));
            Assert.Equal(Visibility.Visible, shiftPanel.Visibility);
            Assert.Contains("$1,020.00", page.ShiftEarnedText);
        });
    }

    [Fact]
    public void WorkPageView_At1200x800_DoesNotClipHorizontally()
    {
        StaTestRunner.Run(() =>
        {
            var (_, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new WorkPageView { DataContext = page };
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
            var badge = Assert.IsType<Border>(view.FindName("WorkBadgeCard"));
            var action = Assert.IsType<Button>(view.FindName("WorkActionButton"));
            Assert.True(badge.ActualWidth > 0d);
            Assert.True(badge.ActualWidth <= view.ActualWidth + 0.5d);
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
