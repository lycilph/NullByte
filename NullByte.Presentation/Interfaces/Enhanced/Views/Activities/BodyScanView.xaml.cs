using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.Activities;

public partial class BodyScanView : UserControl
{
    public static readonly DependencyProperty SelectSkillCommandProperty = DependencyProperty.Register(
        nameof(SelectSkillCommand),
        typeof(ICommand),
        typeof(BodyScanView),
        new PropertyMetadata(null));

    public static readonly DependencyProperty AnimationsEnabledProperty = DependencyProperty.Register(
        nameof(AnimationsEnabled),
        typeof(bool),
        typeof(BodyScanView),
        new PropertyMetadata(true, OnAnimationsEnabledChanged));

    private readonly HashSet<Path> pulsingPaths = [];
    private BodyScanViewModel? subscribedScan;

    public BodyScanView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    public ICommand? SelectSkillCommand
    {
        get => (ICommand?)GetValue(SelectSkillCommandProperty);
        set => SetValue(SelectSkillCommandProperty, value);
    }

    public bool AnimationsEnabled
    {
        get => (bool)GetValue(AnimationsEnabledProperty);
        set => SetValue(AnimationsEnabledProperty, value);
    }

    public bool IsPulsing => pulsingPaths.Count > 0;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        UpdatePulse();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        StopAllPulse();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Unsubscribe(subscribedScan);
        subscribedScan = e.NewValue as BodyScanViewModel;
        Subscribe(subscribedScan);
        StopAllPulse();
        UpdatePulse();
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) ||
            e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
        {
            UpdatePulse();
        }
    }

    private static void OnAnimationsEnabledChanged(DependencyObject dependency, DependencyPropertyChangedEventArgs e)
    {
        ((BodyScanView)dependency).UpdatePulse();
    }

    private void Subscribe(BodyScanViewModel? scan)
    {
        if (scan is null)
            return;
        foreach (var region in scan.Regions)
            region.PropertyChanged += OnRegionPropertyChanged;
    }

    private void Unsubscribe(BodyScanViewModel? scan)
    {
        if (scan is null)
            return;
        foreach (var region in scan.Regions)
            region.PropertyChanged -= OnRegionPropertyChanged;
    }

    private void OnRegionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TrainingSkillViewModel.IsTraining))
            UpdatePulse();
    }

    private void UpdatePulse()
    {
        var scan = DataContext as BodyScanViewModel;
        if (scan is null)
        {
            StopAllPulse();
            return;
        }

        var canPulse = AnimationsEnabled && SystemParameters.ClientAreaAnimation;
        foreach (var region in scan.Regions)
        {
            var path = PathFor(scan, region);
            if (path is null)
                continue;

            var shouldPulse = canPulse && region.IsTraining;
            if (shouldPulse)
            {
                if (!pulsingPaths.Add(path))
                    continue;

                var animation = new DoubleAnimation(1d, 0.45d, TimeSpan.FromSeconds(1.2))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                path.BeginAnimation(OpacityProperty, animation);
            }
            else if (pulsingPaths.Remove(path))
            {
                path.BeginAnimation(OpacityProperty, null);
                path.Opacity = 1d;
            }
        }
    }

    private void StopAllPulse()
    {
        foreach (var path in pulsingPaths)
        {
            path.BeginAnimation(OpacityProperty, null);
            path.Opacity = 1d;
        }
        pulsingPaths.Clear();
    }

    private Path? PathFor(BodyScanViewModel scan, TrainingSkillViewModel region)
    {
        if (ReferenceEquals(region, scan.Arms))
            return ArmsPath;
        if (ReferenceEquals(region, scan.Torso))
            return TorsoPath;
        if (ReferenceEquals(region, scan.Hands))
            return HandsPath;
        if (ReferenceEquals(region, scan.Legs))
            return LegsPath;
        return null;
    }
}
