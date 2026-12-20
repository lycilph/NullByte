using NullByte.Presentation.ViewModels;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NullByte.Presentation.Startup;

public partial class StartupOverlay : UserControl
{
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(380);

    private readonly DispatcherTimer revealTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch clock = new();
    private StartupViewModel? viewModel;
    private TimeSpan lastTickTime;
    private bool hasStarted;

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
        }

        viewModel = e.NewValue as StartupViewModel;
        if (viewModel is not null)
        {
            viewModel.RevealRequested += OnViewModelRevealRequested;
            viewModel.Restarted += OnViewModelRestarted;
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
        revealTimer.Stop();
        clock.Stop();
        Rain.Stop();
    }

    private void BeginSequence()
    {
        hasStarted = true;
        Focus();
        clock.Restart();
        lastTickTime = TimeSpan.Zero;
        revealTimer.Start();
        Rain.Start();
        viewModel?.Advance(TimeSpan.Zero);
    }

    private void OnRevealTick(object? sender, EventArgs e)
    {
        if (viewModel is null || viewModel.IsShellVisible)
            return;

        var now = clock.Elapsed;
        var delta = now - lastTickTime;
        lastTickTime = now;
        viewModel.Advance(delta);
    }

    private void OnViewModelRevealRequested(object? sender, EventArgs e)
    {
        revealTimer.Stop();
        clock.Stop();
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
        clock.Reset();
        BeginAnimation(OpacityProperty, null);
        Opacity = 1d;
        BeginSequence();
    }
}
