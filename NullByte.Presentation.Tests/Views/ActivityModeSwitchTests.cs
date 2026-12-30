using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.Controls;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Views;

public sealed class ActivityModeSwitchTests
{
    private static ActivityView Activity(ActivityMode mode) =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            mode);

    [Fact]
    public void Activity_WhenFocusedOrBackground_UpdatesSelectedStateAndCommands()
    {
        StaTestRunner.Run(() =>
        {
            var game = new FakeGame();
            game.Publish(FakeGame.CreateView(activity: Activity(ActivityMode.Focused)));
            using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
            var control = new ActivityModeSwitch { Activity = presenter };

            Assert.True(control.IsFocusedSelected);
            Assert.False(control.IsBackgroundSelected);
            Assert.True(control.FocusCommand.CanExecute(null));
            Assert.True(control.BackgroundCommand.CanExecute(null));

            game.Publish(FakeGame.CreateView(activity: Activity(ActivityMode.Background)));

            Assert.False(control.IsFocusedSelected);
            Assert.True(control.IsBackgroundSelected);

            game.Publish(FakeGame.CreateView());

            Assert.False(control.IsFocusedSelected);
            Assert.False(control.IsBackgroundSelected);
            Assert.False(control.FocusCommand.CanExecute(null));
            Assert.False(control.BackgroundCommand.CanExecute(null));
        });
    }

    [Fact]
    public void BackgroundCommand_WhenFocused_SubmitsSharedModeCommand()
    {
        StaTestRunner.Run(() =>
        {
            var game = new FakeGame();
            game.Publish(FakeGame.CreateView(activity: Activity(ActivityMode.Focused)));
            game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
            using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
            var control = new ActivityModeSwitch { Activity = presenter };

            control.BackgroundCommand.Execute(null);

            var sent = Assert.Single(game.SentCommands);
            Assert.Equal(Actor.Ui, sent.Actor);
            var command = Assert.IsType<SetActivityModeCommand>(sent.Command);
            Assert.Equal(ActivityMode.Background, command.Mode);
        });
    }
}
