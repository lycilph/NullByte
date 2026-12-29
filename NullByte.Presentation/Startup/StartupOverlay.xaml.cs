using NullByte.Presentation.ViewModels;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NullByte.Presentation.Startup;

public partial class StartupOverlay : UserControl
{
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(380);
    private static readonly TimeSpan SlowTickThreshold = TimeSpan.FromMilliseconds(100);
    private static readonly string TitleAnimationPath = Path.Combine(AppContext.BaseDirectory, "Content", "title_animation.mp4");
    private static readonly Uri TitleAnimationUri = new(TitleAnimationPath, UriKind.Absolute);

    // Normal priority (the default is Background) keeps the boot line cadence steady while the rain is rendering.
    private readonly DispatcherTimer revealTimer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch clock = new();
    private StartupViewModel? viewModel;
    private TimeSpan lastTickTime;
    private bool hasStarted;
    private bool animationStarted;

    public StartupOverlay()
    {
        InitializeComponent();
        revealTimer.Tick += OnRevealTick;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (viewModel is not null)
        {
            viewModel.RevealRequested -= OnViewModelRevealRequested;
            viewModel.Restarted -= OnViewModelRestarted;
            viewModel.BootStarted -= OnViewModelBootStarted;
        }

        viewModel = e.NewValue as StartupViewModel;
        if (viewModel is not null)
        {
            viewModel.RevealRequested += OnViewModelRevealRequested;
            viewModel.Restarted += OnViewModelRestarted;
            viewModel.BootStarted += OnViewModelBootStarted;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (hasStarted)
            return;

        BeginSequence();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        StopRevealTimer();
        StopTitleAnimation();
        Rain.Stop();
    }

    private void BeginSequence()
    {
        hasStarted = true;
        Focus();
        if (viewModel is { Phase: StartupPhase.Animation, IsOverlayVisible: true, IsShellVisible: false })
        {
            if (File.Exists(TitleAnimationPath))
            {
                PlayTitleAnimation();
                return;
            }

            viewModel.CompleteAnimation();
            return;
        }

        BeginBootSequence();
    }

    private void PlayTitleAnimation()
    {
        animationStarted = true;
        TitleAnimation.Source = TitleAnimationUri;
        TitleAnimation.Position = TimeSpan.Zero;
        TitleAnimation.Play();
    }

    private void StopTitleAnimation()
    {
        if (!animationStarted)
            return;

        animationStarted = false;
        TitleAnimation.Stop();
        TitleAnimation.Close();
    }

    private void BeginBootSequence()
    {
        if (viewModel is not { Phase: StartupPhase.Boot, IsOverlayVisible: true, IsShellVisible: false })
            return;

        clock.Restart();
        lastTickTime = TimeSpan.Zero;
        revealTimer.Start();
        _ = StartRainWhenWarmAsync();
        viewModel.Advance(TimeSpan.Zero);
    }

    // The boot text starts immediately; the rain starts once its glyph cache is ready,
    // so the animation never has to build glyphs while frames are being drawn.
    private async Task StartRainWhenWarmAsync()
    {
        var started = Stopwatch.GetTimestamp();
        await Rain.WarmUpAsync();

        if (!IsLoaded || viewModel is not { Phase: StartupPhase.Boot, IsOverlayVisible: true, IsShellVisible: false })
            return;

        Rain.Start();
        Trace.WriteLine($"[Startup] rain started {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms after boot began");
    }

    private void OnTitleAnimationEnded(object sender, RoutedEventArgs e)
    {
        if (viewModel is not { Phase: StartupPhase.Animation })
            return;

        viewModel.CompleteAnimation();
    }

    private void OnTitleAnimationFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (viewModel is not { Phase: StartupPhase.Animation })
            return;

        Trace.WriteLine($"[Startup] title animation failed: {e.ErrorException.Message}");
        viewModel.CompleteAnimation();
    }

    private void OnViewModelBootStarted(object? sender, EventArgs e)
    {
        StopTitleAnimation();
        BeginBootSequence();
    }

    private void OnRevealTick(object? sender, EventArgs e)
    {
        if (viewModel is null || viewModel.IsShellVisible)
            return;

        var now = clock.Elapsed;
        var delta = now - lastTickTime;
        lastTickTime = now;
        if (delta > SlowTickThreshold)
            Trace.WriteLine($"[Startup] boot tick gap {delta.TotalMilliseconds:0} ms");
        viewModel.Advance(delta);
    }

    private void OnViewModelRevealRequested(object? sender, EventArgs e)
    {
        StopRevealTimer();
        var fade = new DoubleAnimation
        {
            From = 1d,
            To = 0d,
            Duration = RevealDuration,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fade.Completed += OnFadeCompleted;
        BeginAnimation(OpacityProperty, fade);
    }

    private void OnFadeCompleted(object? sender, EventArgs e)
    {
        if (viewModel is null || !viewModel.IsShellVisible || !viewModel.IsOverlayVisible)
            return;

        Rain.Stop();
        viewModel.Dismiss();
    }

    private void OnViewModelRestarted(object? sender, EventArgs e)
    {
        revealTimer.Stop();
        StopTitleAnimation();
        BeginAnimation(OpacityProperty, null);
        Opacity = 1d;
        BeginSequence();
    }

    private void StopRevealTimer()
    {
        revealTimer.Stop();
        clock.Stop();
    }
}
