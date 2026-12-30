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
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class TrainingPageViewTests
{
    private static FacilityQueryResult Facility(string id, string name, FacilityKind kind) =>
        new(id, name, kind, 1d, 1m);

    private static CourseQueryResult Course(
        string id,
        string name,
        params CourseOfferQueryResult[] offers) =>
        new(id, name, FacilityKind.Gym, 30m, [], offers.ToImmutableArray());

    private static CourseOfferQueryResult Offer(string facilityId, string skillId, double rate) =>
        new(
            facilityId,
            30m,
            ImmutableDictionary<string, double>.Empty.Add(skillId, rate));

    private static ActivityCatalogQueryResult Catalog() =>
        new(
            [
                Facility("iron-gym", "Iron Gym", FacilityKind.Gym),
                Facility("powerhouse-gym", "Powerhouse Gym", FacilityKind.Gym)
            ],
            [
                Course("strength", "Strength",
                    Offer("iron-gym", "strength", 1d),
                    Offer("powerhouse-gym", "strength", 2d)),
                Course("defense", "Defense",
                    Offer("iron-gym", "defense", 1d),
                    Offer("powerhouse-gym", "defense", 2d)),
                Course("dexterity", "Dexterity",
                    Offer("iron-gym", "dexterity", 0.5d),
                    Offer("powerhouse-gym", "dexterity", 1d)),
                Course("agility", "Agility",
                    Offer("powerhouse-gym", "agility", 2d))
            ],
            [],
            []);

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
                new SkillView("strength", 12, 150d, 100d, 200d),
                new SkillView("defense", 9, 120d, 100d, 200d),
                new SkillView("dexterity", 15, 30d, 0d, 60d),
                new SkillView("agility", 11, 10d, 0d, 40d)
            ]);

    private static (FakeGame Game, TrainingPageViewModel Page, List<IDisposable> Disposables) Create()
    {
        var game = new FakeGame
        {
            QueryHandler = query => query is GetActivityCatalogQuery
                ? Catalog()
                : throw new NotSupportedException()
        };
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn]));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new TrainingPageViewModel(session, activity, new ImmediateDispatcher());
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
            var nested = TryFindVisualChild<T>(child);
            if (nested is not null)
                return nested;
        }
        throw new InvalidOperationException($"No visual child of type {typeof(T).Name} was found.");
    }

    private static T? TryFindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;
            var nested = TryFindVisualChild<T>(child);
            if (nested is not null)
                return nested;
        }
        return null;
    }

    [Fact]
    public void BodyScanView_RegionsExposeAccessibilityStatesCommandsAndPulseSetting()
    {
        StaTestRunner.Run(() =>
        {
            var (game, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new BodyScanView
            {
                DataContext = page.BodyScan,
                SelectSkillCommand = page.SelectSkillCommand
            };
            var host = new Grid { Width = 240, Height = 360 };
            host.Children.Add(view);
            host.Measure(new Size(240, 360));
            host.Arrange(new Rect(0, 0, 240, 360));
            Layout(host);

            var arms = Assert.IsType<Button>(view.FindName("ArmsRegion"));
            var torso = Assert.IsType<Button>(view.FindName("TorsoRegion"));
            var hands = Assert.IsType<Button>(view.FindName("HandsRegion"));
            var legs = Assert.IsType<Button>(view.FindName("LegsRegion"));
            var bodyImage = Assert.IsType<Image>(view.FindName("BodyImage"));

            Assert.Equal("Arms, strength level 12", AutomationProperties.GetName(arms));
            Assert.Equal("Torso, defense level 9", AutomationProperties.GetName(torso));
            Assert.Equal("Hands, dexterity level 15", AutomationProperties.GetName(hands));
            Assert.Equal("Legs, agility level 11, not offered at Iron Gym", AutomationProperties.GetName(legs));
            Assert.True(arms.Focusable);
            Assert.True(torso.Focusable);
            Assert.True(hands.Focusable);
            Assert.True(legs.Focusable);
            Assert.Equal("strength", arms.CommandParameter);
            Assert.Equal(1d, bodyImage.Opacity);
            Assert.EndsWith("TrainingArms.jpg", ImageUri(bodyImage));

            torso.Command!.Execute(torso.CommandParameter);
            Layout(host);
            Assert.Equal("defense", page.SelectedSkill?.SkillId);
            Assert.EndsWith("TrainingTorso.jpg", ImageUri(bodyImage));

            legs.Command!.Execute(legs.CommandParameter);
            Layout(host);
            Assert.Equal("agility", page.SelectedSkill?.SkillId);
            Assert.True(page.Skills.Single(skill => skill.SkillId == "agility").IsUnavailable);
            Assert.EndsWith("TrainingLegs.jpg", ImageUri(bodyImage));
            Assert.Equal(0.45d, bodyImage.Opacity, 3);

            game.Publish(FakeGame.CreateView(
                player: Player(),
                unlocked: [UnlockIds.ActivitiesLearn],
                activity: TestActivity.View(
                    new ActivityTarget.Training("strength", "iron-gym"),
                    new ActivityLabelView("Strength", "Iron Gym"),
                    ActivityMode.Focused)));
            Layout(host);

            Assert.EndsWith("TrainingArms.jpg", ImageUri(bodyImage));
            Assert.Contains("training", AutomationProperties.GetName(arms));
            Assert.Equal(SystemParameters.ClientAreaAnimation, view.IsPulsing);
            Assert.Equal(SystemParameters.ClientAreaAnimation, bodyImage.HasAnimatedProperties);

            view.AnimationsEnabled = false;
            Assert.False(view.IsPulsing);
            Assert.False(bodyImage.HasAnimatedProperties);

            view.AnimationsEnabled = true;
            Assert.Equal(SystemParameters.ClientAreaAnimation, view.IsPulsing);
        });
    }

    private static string ImageUri(Image image) =>
        Assert.IsType<BitmapImage>(image.Source).UriSource.OriginalString;

    [Fact]
    public void TrainingPageView_ActionButtonAndSkillCardsUsePageCommands()
    {
        StaTestRunner.Run(() =>
        {
            var (_, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new TrainingPageView { DataContext = page };
            var host = new Grid { Width = 720, Height = 700 };
            host.Children.Add(view);
            host.Measure(new Size(720, 700));
            host.Arrange(new Rect(0, 0, 720, 700));
            Layout(host);

            var action = Assert.IsType<Button>(view.FindName("TrainingActionButton"));
            Assert.Same(page.ToggleTrainingCommand, action.Command);
            Assert.Equal("Start strength training", AutomationProperties.GetName(action));
            Assert.True(action.Focusable);

            var list = Assert.IsType<ItemsControl>(view.FindName("TrainingSkillsList"));
            Assert.Equal(4, list.Items.Count);
            var strengthContainer = list.ItemContainerGenerator.ContainerFromItem(page.Skills[0]);
            var strengthCard = FindVisualChild<Button>(strengthContainer);
            Assert.Same(page.SelectSkillCommand, strengthCard.Command);
            Assert.Equal("Arms, strength level 12", AutomationProperties.GetName(strengthCard));
            Assert.True(strengthCard.Focusable);

            page.SelectSkillCommand.Execute("defense");
            Layout(host);

            Assert.Equal("Start defense training", action.TextOrContent());
            Assert.Equal("Start defense training", AutomationProperties.GetName(action));
            Assert.True(action.Command!.CanExecute(null));
        });
    }

    [Fact]
    public void TrainingPageView_At1200x800_DoesNotClipHorizontally()
    {
        StaTestRunner.Run(() =>
        {
            var (_, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new TrainingPageView { DataContext = page };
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

            var layout = Assert.IsType<WrapPanel>(view.FindName("TrainingBodyLayout"));
            var bodyPanel = Assert.IsType<Border>(view.FindName("TrainingBodyPanel"));
            var cardsPanel = Assert.IsType<StackPanel>(view.FindName("TrainingCardsPanel"));

            Assert.True(layout.ActualWidth > 0d);
            Assert.InRange(bodyPanel.ActualWidth, 190d, 201d);
            Assert.InRange(cardsPanel.ActualWidth, 250d, 257d);
            Assert.True(bodyPanel.ActualHeight > 0d);
            Assert.True(cardsPanel.ActualHeight > 0d);
            foreach (FrameworkElement child in layout.Children)
            {
                Assert.True(
                    child.ActualWidth <= layout.ActualWidth + 0.5d,
                    $"Child width {child.ActualWidth} exceeds layout width {layout.ActualWidth}.");
                var origin = child.TranslatePoint(new Point(0d, 0d), layout);
                Assert.True(origin.X >= -0.5d, $"Child starts left of the layout at {origin.X}.");
                Assert.True(
                    origin.X + child.ActualWidth <= layout.ActualWidth + 0.5d,
                    $"Child right edge {origin.X + child.ActualWidth} exceeds layout width {layout.ActualWidth}.");
            }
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

internal static class ButtonTestExtensions
{
    public static string? TextOrContent(this Button button) =>
        button.Content is TextBlock text ? text.Text : button.Content?.ToString();
}
