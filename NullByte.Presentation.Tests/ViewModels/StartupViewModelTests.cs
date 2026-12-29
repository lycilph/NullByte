using NullByte.Presentation.Startup;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class StartupViewModelTests
{
    private static readonly BootLine[] TestLines =
    [
        new(TimeSpan.Zero, "first", BootLineKind.Detail),
        new(TimeSpan.FromSeconds(1), "second", BootLineKind.Status),
        new(TimeSpan.FromSeconds(2), "third", BootLineKind.Ready)
    ];

    private static StartupViewModel CreateViewModel(bool startWithAnimation = false) =>
        new(() => new BootSequence(TestLines, TimeSpan.FromSeconds(3)), startWithAnimation);

    [Fact]
    public void Advance_WhenLinesAreDue_RevealsLinesAndUpdatesProgress()
    {
        var viewModel = CreateViewModel();

        viewModel.Advance(TimeSpan.Zero);

        Assert.Equal(["first"], viewModel.Lines.Select(line => line.Text));
        Assert.Equal("0%", viewModel.ProgressText);

        viewModel.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["first", "second"], viewModel.Lines.Select(line => line.Text));
        Assert.Equal("33%", viewModel.ProgressText);
    }

    [Fact]
    public void Advance_WhenSequenceCompletes_EntersRevealAndRaisesRevealRequestedOnce()
    {
        var viewModel = CreateViewModel();
        var revealCount = 0;
        viewModel.RevealRequested += (_, _) => revealCount++;

        viewModel.Advance(TimeSpan.Zero);
        viewModel.Advance(TimeSpan.FromSeconds(1));
        viewModel.Advance(TimeSpan.FromSeconds(1));

        Assert.False(viewModel.IsShellVisible);
        Assert.Equal(0, revealCount);
        Assert.Equal("INITIALIZING NB-0001", viewModel.StatusText);

        viewModel.Advance(TimeSpan.FromSeconds(1));

        Assert.True(viewModel.IsShellVisible);
        Assert.True(viewModel.IsOverlayVisible);
        Assert.False(viewModel.IsHintVisible);
        Assert.Equal("SYSTEM READY // ENTERING TERMINAL", viewModel.StatusText);
        Assert.Equal("100%", viewModel.ProgressText);
        Assert.Equal(1, revealCount);

        viewModel.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, revealCount);
    }

    [Fact]
    public void Skip_WhileRunning_RevealsImmediatelyAndRaisesRevealRequestedOnce()
    {
        var viewModel = CreateViewModel();
        var revealCount = 0;
        viewModel.RevealRequested += (_, _) => revealCount++;

        viewModel.Skip();
        viewModel.Skip();

        Assert.True(viewModel.IsShellVisible);
        Assert.False(viewModel.IsHintVisible);
        Assert.Equal(1d, viewModel.Progress);
        Assert.Equal("100%", viewModel.ProgressText);
        Assert.Equal("MANUAL OVERRIDE // ENTERING TERMINAL", viewModel.StatusText);
        Assert.Equal(1, revealCount);
    }

    [Fact]
    public void Dismiss_WhenRevealing_HidesOverlayAndRaisesDismissedOnce()
    {
        var viewModel = CreateViewModel();
        var dismissedCount = 0;
        viewModel.Dismissed += (_, _) => dismissedCount++;
        viewModel.Skip();

        viewModel.Dismiss();
        viewModel.Dismiss();

        Assert.False(viewModel.IsOverlayVisible);
        Assert.True(viewModel.IsShellVisible);
        Assert.Equal(1, dismissedCount);
    }

    [Fact]
    public void Dismiss_BeforeReveal_DoesNothing()
    {
        var viewModel = CreateViewModel();
        var dismissedCount = 0;
        viewModel.Dismissed += (_, _) => dismissedCount++;

        viewModel.Dismiss();

        Assert.True(viewModel.IsOverlayVisible);
        Assert.Equal(0, dismissedCount);
    }

    [Fact]
    public void Restart_AfterDismiss_ResetsOverlayAndRaisesRestarted()
    {
        var viewModel = CreateViewModel();
        var restartedCount = 0;
        viewModel.Restarted += (_, _) => restartedCount++;
        viewModel.Advance(TimeSpan.Zero);
        viewModel.Skip();
        viewModel.Dismiss();

        viewModel.Restart();

        Assert.Empty(viewModel.Lines);
        Assert.Equal(0d, viewModel.Progress);
        Assert.Equal("0%", viewModel.ProgressText);
        Assert.Equal("INITIALIZING NB-0001", viewModel.StatusText);
        Assert.False(viewModel.IsShellVisible);
        Assert.True(viewModel.IsOverlayVisible);
        Assert.True(viewModel.IsHintVisible);
        Assert.Equal(1, restartedCount);
    }

    [Fact]
    public void Restart_WhileOverlayVisible_DoesNotReset()
    {
        var viewModel = CreateViewModel();
        viewModel.Advance(TimeSpan.Zero);

        viewModel.Restart();

        Assert.Single(viewModel.Lines);
        Assert.False(viewModel.RestartCommand.CanExecute(null));
    }

    [Fact]
    public void InitialState_WithoutAnimation_StartsInBootPhase()
    {
        var viewModel = CreateViewModel(startWithAnimation: false);

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.False(viewModel.IsAnimationVisible);
        Assert.True(viewModel.IsBootVisible);
        Assert.True(viewModel.IsHintVisible);
    }

    [Fact]
    public void InitialState_WithAnimation_ShowsAnimationAndIgnoresBootAdvance()
    {
        var viewModel = CreateViewModel(startWithAnimation: true);

        Assert.Equal(StartupPhase.Animation, viewModel.Phase);
        Assert.True(viewModel.IsAnimationVisible);
        Assert.False(viewModel.IsBootVisible);
        Assert.True(viewModel.IsHintVisible);

        viewModel.Advance(TimeSpan.Zero);
        viewModel.Advance(TimeSpan.FromSeconds(10));

        Assert.Empty(viewModel.Lines);
        Assert.Equal(0d, viewModel.Progress);
        Assert.False(viewModel.IsShellVisible);
    }

    [Fact]
    public void CompleteAnimation_DuringAnimation_StartsBootWithoutRevealingShell()
    {
        var viewModel = CreateViewModel(startWithAnimation: true);
        var bootStartedCount = 0;
        var revealCount = 0;
        viewModel.BootStarted += (_, _) => bootStartedCount++;
        viewModel.RevealRequested += (_, _) => revealCount++;

        viewModel.CompleteAnimation();
        viewModel.CompleteAnimation();

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.False(viewModel.IsAnimationVisible);
        Assert.True(viewModel.IsBootVisible);
        Assert.False(viewModel.IsShellVisible);
        Assert.True(viewModel.IsHintVisible);
        Assert.Equal(1, bootStartedCount);
        Assert.Equal(0, revealCount);

        viewModel.Advance(TimeSpan.Zero);

        Assert.Equal(["first"], viewModel.Lines.Select(line => line.Text));
    }

    [Fact]
    public void Skip_DuringAnimation_StartsBootWithoutRevealingShell()
    {
        var viewModel = CreateViewModel(startWithAnimation: true);
        var bootStartedCount = 0;
        var revealCount = 0;
        viewModel.BootStarted += (_, _) => bootStartedCount++;
        viewModel.RevealRequested += (_, _) => revealCount++;

        viewModel.Skip();

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.False(viewModel.IsShellVisible);
        Assert.Equal(0d, viewModel.Progress);
        Assert.Equal(1, bootStartedCount);
        Assert.Equal(0, revealCount);

        viewModel.Skip();

        Assert.True(viewModel.IsShellVisible);
        Assert.Equal("MANUAL OVERRIDE // ENTERING TERMINAL", viewModel.StatusText);
        Assert.Equal(1, revealCount);
    }

    [Fact]
    public void SkipStartup_SkipsAnimationAndBootAndRevealsWithoutOverlay()
    {
        var viewModel = CreateViewModel(startWithAnimation: true);
        var revealCount = 0;
        var dismissedCount = 0;
        viewModel.RevealRequested += (_, _) => revealCount++;
        viewModel.Dismissed += (_, _) => dismissedCount++;

        viewModel.SkipStartup();
        viewModel.SkipStartup();

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.True(viewModel.IsShellVisible);
        Assert.False(viewModel.IsOverlayVisible);
        Assert.False(viewModel.IsAnimationVisible);
        Assert.False(viewModel.IsBootVisible);
        Assert.False(viewModel.IsHintVisible);
        Assert.Equal(1d, viewModel.Progress);
        Assert.Equal("100%", viewModel.ProgressText);
        Assert.Equal("MANUAL OVERRIDE // ENTERING TERMINAL", viewModel.StatusText);
        Assert.Equal(1, revealCount);
        Assert.Equal(1, dismissedCount);
        Assert.False(viewModel.SkipCommand.CanExecute(null));
        Assert.True(viewModel.RestartCommand.CanExecute(null));

        viewModel.Advance(TimeSpan.FromSeconds(10));

        Assert.Empty(viewModel.Lines);
    }

    [Fact]
    public void SkipStartup_WithoutAnimationPhase_SkipsBootAndRevealsWithoutOverlay()
    {
        var viewModel = CreateViewModel(startWithAnimation: false);
        var revealCount = 0;
        viewModel.RevealRequested += (_, _) => revealCount++;

        viewModel.SkipStartup();

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.True(viewModel.IsShellVisible);
        Assert.False(viewModel.IsOverlayVisible);
        Assert.Equal(1d, viewModel.Progress);
        Assert.Equal(1, revealCount);
    }

    [Fact]
    public void Restart_AfterDismiss_StartsBootWithoutReplayingAnimation()
    {
        var viewModel = CreateViewModel(startWithAnimation: true);
        viewModel.Skip();
        viewModel.Skip();
        viewModel.Dismiss();
        var restartedCount = 0;
        viewModel.Restarted += (_, _) => restartedCount++;

        viewModel.Restart();

        Assert.Equal(StartupPhase.Boot, viewModel.Phase);
        Assert.False(viewModel.IsAnimationVisible);
        Assert.True(viewModel.IsBootVisible);
        Assert.True(viewModel.IsHintVisible);
        Assert.Equal(1, restartedCount);
    }
}
