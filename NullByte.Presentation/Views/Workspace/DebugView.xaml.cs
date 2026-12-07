using NullByte.ViewModels.Workspace;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace NullByte.Views.Workspace;

public partial class DebugView : UserControl
{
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
        SetInitialPanelState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => AttachViewModel(null);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            AttachViewModel(e.NewValue as DebugViewModel);
            SetInitialPanelState();
        }
    }

    private void AttachViewModel(DebugViewModel? next)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        viewModel = next;

        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void SetInitialPanelState()
    {
        Height = double.NaN;
        Visibility = viewModel?.IsPanelVisible == true ? Visibility.Visible : Visibility.Collapsed;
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
        AnimateHeight("ExpandPanelAnimation", 0, PanelContent.DesiredSize.Height, () =>
        {
            BeginAnimation(HeightProperty, null);
            Height = double.NaN;
        });
    }

    private void CollapsePanel()
    {
        if (!IsLoaded || Visibility != Visibility.Visible)
            return;

        var currentHeight = ActualHeight;
        BeginAnimation(HeightProperty, null);
        Height = currentHeight;

        AnimateHeight("CollapsePanelAnimation", currentHeight, 0, () =>
        {
            BeginAnimation(HeightProperty, null);
            Height = double.NaN;
            Visibility = Visibility.Collapsed;
        });
    }

    private void AnimateHeight(string resourceKey, double from, double to, Action completed)
    {
        var animation = (DoubleAnimation)FindResource(resourceKey);
        animation = animation.Clone();
        animation.From = from;
        animation.To = to;
        animation.Completed += (_, _) => completed();
        BeginAnimation(HeightProperty, animation);
    }
}
