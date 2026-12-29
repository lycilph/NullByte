using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Activities;

public sealed class ActivityBlockingBindingTests
{
    [Fact]
    public void Binding_CurrentFocusedActivity_BlocksTerminalImmediatelyAndFollowsChanges()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Focused)));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var terminal = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var binding = new ActivityBlockingBinding(activity, terminal);

        Assert.True(activity.IsBlocking);
        Assert.True(terminal.IsBlocked);
        Assert.False(terminal.IsInputEnabled);

        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Background)));

        Assert.False(activity.IsBlocking);
        Assert.False(terminal.IsBlocked);
        Assert.True(terminal.IsInputEnabled);
    }

    [Fact]
    public void Binding_Disposed_StopsUpdatingTerminalBlocking()
    {
        var game = new FakeGame();
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var terminal = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        var binding = new ActivityBlockingBinding(activity, terminal);
        binding.Dispose();

        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Focused)));

        Assert.True(activity.IsBlocking);
        Assert.False(terminal.IsBlocked);
    }

    private static ActivityView CreateActivity(ActivityMode mode) =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            mode);
}
