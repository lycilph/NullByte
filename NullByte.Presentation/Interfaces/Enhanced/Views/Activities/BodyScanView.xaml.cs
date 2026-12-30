using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.Activities;

public partial class BodyScanView : UserControl
{
    private const double MutedOpacity = 0.45d;

    private static readonly BitmapImage DefaultBodyImage = LoadImage("TrainingBody.jpg");
    private static readonly BitmapImage ArmsImage = LoadImage("TrainingArms.jpg");
    private static readonly BitmapImage TorsoImage = LoadImage("TrainingTorso.jpg");
    private static readonly BitmapImage HandsImage = LoadImage("TrainingHands.jpg");
    private static readonly BitmapImage LegsImage = LoadImage("TrainingLegs.jpg");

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

    private BodyScanViewModel? subscribedScan;
    private bool isPulsing;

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

    public bool IsPulsing => isPulsing;

    private static BitmapImage LoadImage(string fileName)
    {
        var image = new BitmapImage(new Uri(
            $"pack://application:,,,/NullByte;component/Interfaces/Enhanced/Resources/{fileName}",
            UriKind.Absolute));
        image.Freeze();
        return image;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        UpdateState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        StopPulse();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Unsubscribe(subscribedScan);
        subscribedScan = e.NewValue as BodyScanViewModel;
        Subscribe(subscribedScan);
        UpdateState();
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
        if (e.PropertyName is nameof(TrainingSkillViewModel.IsTraining)
            or nameof(TrainingSkillViewModel.IsSelected)
            or nameof(TrainingSkillViewModel.IsUnavailable))
        {
            UpdateState();
        }
    }

    private void UpdateState()
    {
        StopPulse();
        UpdateBodyImage();
        UpdatePulse();
    }

    private void UpdateBodyImage()
    {
        var scan = DataContext as BodyScanViewModel;
        if (scan is null)
        {
            BodyImage.Source = DefaultBodyImage;
            BodyImage.Opacity = 1d;
            return;
        }

        var region = scan.Regions.FirstOrDefault(candidate => candidate.IsTraining)
            ?? scan.Regions.FirstOrDefault(candidate => candidate.IsSelected);
        if (region is null)
        {
            BodyImage.Source = DefaultBodyImage;
            BodyImage.Opacity = 1d;
            return;
        }

        BodyImage.Source = ImageFor(scan, region);
        BodyImage.Opacity = region.IsUnavailable ? MutedOpacity : 1d;
    }

    private static BitmapImage? ImageFor(BodyScanViewModel scan, TrainingSkillViewModel region)
    {
        if (ReferenceEquals(region, scan.Arms))
            return ArmsImage;
        if (ReferenceEquals(region, scan.Torso))
            return TorsoImage;
        if (ReferenceEquals(region, scan.Hands))
            return HandsImage;
        if (ReferenceEquals(region, scan.Legs))
            return LegsImage;
        return null;
    }

    private void UpdatePulse()
    {
        var scan = DataContext as BodyScanViewModel;
        var canPulse = AnimationsEnabled && SystemParameters.ClientAreaAnimation;
        var shouldPulse = canPulse && scan is not null &&
            scan.Regions.Any(region => region.IsTraining);
        if (shouldPulse)
        {
            if (isPulsing)
                return;
            var animation = new DoubleAnimation(1d, MutedOpacity, TimeSpan.FromSeconds(1.2))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            BodyImage.BeginAnimation(OpacityProperty, animation);
            isPulsing = true;
        }
        else
        {
            StopPulse();
        }
    }

    private void StopPulse()
    {
        if (!isPulsing)
            return;
        BodyImage.BeginAnimation(OpacityProperty, null);
        BodyImage.Opacity = 1d;
        isPulsing = false;
    }
}
