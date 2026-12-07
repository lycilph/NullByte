using NullByte.ViewModels.Workspace;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace NullByte.Views.Workspace;

public partial class DebugView : UserControl
{
    private const double AnimationDurationMilliseconds = 180;
    private DebugViewModel? viewModel;

    public DebugView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as DebugViewModel);
        if (viewModel?.IsPanelVisible == true)
        {
            Visibility = Visibility.Visible;
            Height = double.NaN;
        }
        else
        {
            Visibility = Visibility.Collapsed;
            Height = double.NaN;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => AttachViewModel(null);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
            AttachViewModel(e.NewValue as DebugViewModel);
    }

    private void AttachViewModel(DebugViewModel? next)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel = next;
        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DebugViewModel.IsPanelVisible))
            return;
        Dispatcher.BeginInvoke(() =>
        {
            if (viewModel?.IsPanelVisible == true)
                ExpandPanel();
            else
                CollapsePanel();
        });
    }

    private void ExpandPanel()
    {
        if (!IsLoaded)
            return;
        Visibility = Visibility.Visible;
        BeginAnimation(HeightProperty, null);
        Height = 0;
        UpdateLayout();
        PanelContent.Measure(new Size(Math.Max(0, ActualWidth), double.PositiveInfinity));
        var targetHeight = PanelContent.DesiredSize.Height;
        var animation = new DoubleAnimation(0, targetHeight, TimeSpan.FromMilliseconds(AnimationDurationMilliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) =>
        {
            BeginAnimation(HeightProperty, null);
            Height = double.NaN;
        };
        BeginAnimation(HeightProperty, animation);
    }

    private void CollapsePanel()
    {
        if (!IsLoaded || Visibility != Visibility.Visible)
            return;
        var currentHeight = ActualHeight;
        BeginAnimation(HeightProperty, null);
        Height = currentHeight;
        var animation = new DoubleAnimation(currentHeight, 0, TimeSpan.FromMilliseconds(AnimationDurationMilliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        animation.Completed += (_, _) =>
        {
            BeginAnimation(HeightProperty, null);
            Height = double.NaN;
            Visibility = Visibility.Collapsed;
        };
        BeginAnimation(HeightProperty, animation);
    }
}
