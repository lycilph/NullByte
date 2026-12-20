using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NullByte.Presentation.Startup;

public partial class StartupOverlay : UserControl
{
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(380);

    private readonly ObservableCollection<BootLine> visibleLines = [];
    private readonly DispatcherTimer revealTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch clock = new();
    private BootSequence sequence = BootSequence.CreateDefault();
    private TimeSpan lastTickTime;
    private bool revealStarted;
    private bool dismissed;
    private bool hasStarted;

    public StartupOverlay()
    {
        InitializeComponent();
        BootLines.ItemsSource = visibleLines;
        revealTimer.Tick += OnRevealTick;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public event EventHandler? RevealRequested;

    public event EventHandler? Dismissed;

    public void Skip()
    {
        if (revealStarted)
            return;

        sequence.Skip();
        StartReveal(skipped: true);
    }

    public void Restart()
    {
        revealTimer.Stop();
        clock.Reset();
        sequence = BootSequence.CreateDefault();
        visibleLines.Clear();
        revealStarted = false;
        dismissed = false;
        hasStarted = false;
        BeginAnimation(OpacityProperty, null);
        Opacity = 1d;
        Visibility = Visibility.Visible;
        IsHitTestVisible = true;
        StatusText.Text = "INITIALIZING NB-0001";
        HintText.Visibility = Visibility.Visible;
        BootProgress.Value = 0d;
        ProgressText.Text = "0%";
        BeginSequence();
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
        OnRevealTick(revealTimer, EventArgs.Empty);
    }

    private void OnRevealTick(object? sender, EventArgs e)
    {
        if (revealStarted)
            return;

        var now = clock.Elapsed;
        var delta = now - lastTickTime;
        lastTickTime = now;
        foreach (var line in sequence.AdvanceBy(delta))
            visibleLines.Add(line);

        UpdateProgress();

        if (sequence.IsComplete)
            StartReveal(skipped: false);
    }

    private void UpdateProgress()
    {
        BootProgress.Value = sequence.Progress;
        ProgressText.Text = string.Create(CultureInfo.InvariantCulture, $"{sequence.Progress * 100d:0}%");
    }

    private void StartReveal(bool skipped)
    {
        revealStarted = true;
        revealTimer.Stop();
        clock.Stop();
        UpdateProgress();
        StatusText.Text = skipped
            ? "MANUAL OVERRIDE // ENTERING TERMINAL"
            : "SYSTEM READY // ENTERING TERMINAL";
        HintText.Visibility = Visibility.Collapsed;

        RevealRequested?.Invoke(this, EventArgs.Empty);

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
        if (dismissed)
            return;

        dismissed = true;
        Rain.Stop();
        Visibility = Visibility.Collapsed;
        Dismissed?.Invoke(this, EventArgs.Empty);
    }
}
