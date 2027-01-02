using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Shared.Controls;

public partial class DebugPanel : UserControl
{
    private const double FallbackDrawerWidth = 340;
    private const double DrawerMargin = 12;
    private static readonly TimeSpan AnimationDuration = TimeSpan.FromMilliseconds(180);

    private DebugViewModel? viewModel;
    private GameLoopMonitorWindow? loopMonitorWindow;

    public DebugPanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    public event EventHandler? Dismissed;

    public void FocusPanel()
    {
        if (viewModel?.IsPanelVisible != true || !IsLoaded)
            return;
        FocusAmountBox();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as DebugViewModel);
        SetInitialPanelState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsLoaded)
            return;

        AttachViewModel(e.NewValue as DebugViewModel);
        SetInitialPanelState();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && viewModel?.IsPanelVisible != true)
            SetInitialPanelState();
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
        var isVisible = viewModel?.IsPanelVisible == true;
        Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        Scrim.Opacity = isVisible ? 1d : 0d;
        PanelContent.Opacity = isVisible ? 1d : 0d;
        DrawerTransform.X = isVisible ? 0d : ClosedOffset;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DebugViewModel.IsPanelVisible))
            return;

        Dispatcher.BeginInvoke(() =>
        {
            if (viewModel?.IsPanelVisible == true)
                ExpandDrawer();
            else
                CollapseDrawer();
        });
    }

    private void OnOpenLoopMonitorClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.LoopMonitor is not { } monitor)
            return;

        if (loopMonitorWindow is not null)
        {
            loopMonitorWindow.WindowState = WindowState.Normal;
            loopMonitorWindow.Activate();
            return;
        }

        var owner = viewModel;
        owner.IsLoopRecordingEnabled = true;
        loopMonitorWindow = new GameLoopMonitorWindow(monitor)
        {
            DataContext = owner,
            Owner = Window.GetWindow(this)
        };
        loopMonitorWindow.Closed += (_, _) =>
        {
            owner.IsLoopRecordingEnabled = false;
            loopMonitorWindow = null;
        };
        loopMonitorWindow.Show();
    }

    private void OnScrimMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (viewModel?.IsPanelVisible == true)
            viewModel.IsPanelVisible = false;
        e.Handled = true;
    }

    private double ClosedOffset => (PanelContent.ActualWidth > 0 ? PanelContent.ActualWidth : FallbackDrawerWidth) + DrawerMargin;

    private void ExpandDrawer()
    {
        if (!IsLoaded)
            return;

        Visibility = Visibility.Visible;
        DrawerTransform.BeginAnimation(TranslateTransform.XProperty, null);
        PanelContent.BeginAnimation(OpacityProperty, null);
        Scrim.BeginAnimation(OpacityProperty, null);
        DrawerTransform.X = ClosedOffset;
        PanelContent.Opacity = 0d;
        Scrim.Opacity = 0d;

        DrawerTransform.BeginAnimation(
            TranslateTransform.XProperty,
            CreateAnimation(ClosedOffset, 0d, EasingMode.EaseOut));
        PanelContent.BeginAnimation(
            OpacityProperty,
            CreateAnimation(0d, 1d, EasingMode.EaseOut));
        Scrim.BeginAnimation(
            OpacityProperty,
            CreateAnimation(0d, 1d, EasingMode.EaseOut));

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (viewModel?.IsPanelVisible != true)
                return;
            FocusAmountBox();
        });
    }

    private void FocusAmountBox()
    {
        AmountBox.Focus();
        AmountBox.SelectAll();
    }

    private void CollapseDrawer()
    {
        if (!IsLoaded || Visibility != Visibility.Visible)
            return;

        var slide = CreateAnimation(DrawerTransform.X, ClosedOffset, EasingMode.EaseIn);
        slide.Completed += (_, _) =>
        {
            if (viewModel?.IsPanelVisible == true)
                return;
            Visibility = Visibility.Collapsed;
            Dismissed?.Invoke(this, EventArgs.Empty);
        };
        DrawerTransform.BeginAnimation(TranslateTransform.XProperty, slide);
        PanelContent.BeginAnimation(
            OpacityProperty,
            CreateAnimation(PanelContent.Opacity, 0d, EasingMode.EaseIn));
        Scrim.BeginAnimation(
            OpacityProperty,
            CreateAnimation(Scrim.Opacity, 0d, EasingMode.EaseIn));
    }

    private static DoubleAnimation CreateAnimation(double from, double to, EasingMode easingMode)
    {
        return new DoubleAnimation(from, to, AnimationDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = easingMode }
        };
    }
}
