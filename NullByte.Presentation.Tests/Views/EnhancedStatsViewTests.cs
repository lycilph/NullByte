using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Interfaces.Enhanced.Views;
using NullByte.Presentation.Shared.Activities;

namespace NullByte.Presentation.Tests.Views;

public sealed class EnhancedStatsViewTests
{
    [Fact]
    public void ActivitySection_BackgroundActivity_ShowsModeAndIconActions()
    {
        StaTestRunner.Run(() =>
        {
            var game = new FakeGame();
            game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Background)));
            var dispatcher = new ImmediateDispatcher();
            using var activity = new ActivityPresenter(game, dispatcher);
            using var viewModel = new EnhancedStatsViewModel(game, activity, dispatcher);
            var view = CreateHostedView(viewModel);

            var mode = (TextBlock)view.FindName("ActivityModeText");
            var title = (TextBlock)view.FindName("ActivityTitleText");
            var actions = (StackPanel)view.FindName("ActivityActionsPanel");
            var focus = (Button)view.FindName("ActivityFocusButton");
            var stop = (Button)view.FindName("ActivityStopButton");

            Assert.Equal("BACKGROUND · STUDY", mode.Text);
            Assert.Equal("Algorithms at Rothman University", title.Text);
            Assert.Equal(Visibility.Visible, actions.Visibility);
            Assert.Equal(2, actions.Children.Count);
            Assert.True(focus.Command.CanExecute(null));
            Assert.True(stop.Command.CanExecute(null));
            Assert.Same(activity.FocusCommand, focus.Command);
            Assert.Same(activity.StopCommand, stop.Command);
        });
    }

    [Fact]
    public void ActivitySection_FocusedActivity_ShowsModeAndHidesBackgroundActions()
    {
        StaTestRunner.Run(() =>
        {
            var game = new FakeGame();
            game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Focused)));
            var dispatcher = new ImmediateDispatcher();
            using var activity = new ActivityPresenter(game, dispatcher);
            using var viewModel = new EnhancedStatsViewModel(game, activity, dispatcher);
            var view = CreateHostedView(viewModel);

            var mode = (TextBlock)view.FindName("ActivityModeText");
            var actions = (StackPanel)view.FindName("ActivityActionsPanel");

            Assert.Equal("FOCUSED · STUDY", mode.Text);
            Assert.Equal(Visibility.Collapsed, actions.Visibility);
        });
    }

    private static ActivityView CreateActivity(ActivityMode mode) =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            mode);

    private static EnhancedStatsView CreateHostedView(EnhancedStatsViewModel viewModel)
    {
        var view = new EnhancedStatsView { DataContext = viewModel };
        var host = new Grid { Width = 260, Height = 800 };
        host.Children.Add(view);
        host.Measure(new Size(260, 800));
        host.Arrange(new Rect(0, 0, 260, 800));
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        return view;
    }
}
