using NullByte.ViewModels.Workspace;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NullByte.Views.Workspace;

public partial class DebugView : UserControl
{
    private const double FallbackDrawerWidth = 340;
    private const double DrawerMargin = 24;
    private static readonly TimeSpan AnimationDuration = TimeSpan.FromMilliseconds(180);

    private DebugViewModel? viewModel;
    private Window? attachedWindow;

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
        AttachWindowMouseHandler();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DetachWindowMouseHandler();
        AttachViewModel(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            AttachViewModel(e.NewValue as DebugViewModel);
            SetInitialPanelState();
        }
    }

    private void AttachWindowMouseHandler()
    {
        var window = Window.GetWindow(this);
        if (ReferenceEquals(window, attachedWindow))
            return;

        DetachWindowMouseHandler();
        attachedWindow = window;
        if (attachedWindow is not null)
            attachedWindow.PreviewMouseDown += OnWindowPreviewMouseDown;
    }

    private void DetachWindowMouseHandler()
    {
        if (attachedWindow is not null)
            attachedWindow.PreviewMouseDown -= OnWindowPreviewMouseDown;
        attachedWindow = null;
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || viewModel?.IsPanelVisible != true)
            return;

        // Clicking outside the drawer hides it. While the panel is open the
        // green-tinted scrim in WorkspaceView is the hit target there, so the
        // click dismisses the panel instead of reaching the workspace beneath.
        // Hit-test ancestry alone is not sufficient: clicks on hit-test
        // transparent areas inside the panel (gaps between cards, empty
        // scroll area, spaces between text glyphs) fall through to the
        // workspace below, so also treat any point geometrically inside
        // this drawer as an inside click.
        if (e.Source is DependencyObject source && IsOutsidePanelContent(source) && !IsInsideDrawer(e))
            viewModel.IsPanelVisible = false;
    }

    private bool IsInsideDrawer(MouseButtonEventArgs e)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
            return false;

        var position = e.GetPosition(this);
        return position.X >= 0 && position.Y >= 0 && position.X <= ActualWidth && position.Y <= ActualHeight;
    }

    private bool IsOutsidePanelContent(DependencyObject source)
    {
        for (DependencyObject? current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, PanelContent))
                return false;
        }

        return true;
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
        PanelContent.Opacity = isVisible ? 1 : 0;
        DrawerTransform.X = isVisible ? 0 : ClosedOffset;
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

    private double ClosedOffset => (ActualWidth > 0 ? ActualWidth : FallbackDrawerWidth) + DrawerMargin;

    private void ExpandDrawer()
    {
        if (!IsLoaded)
            return;

        Visibility = Visibility.Visible;
        DrawerTransform.X = ClosedOffset;
        PanelContent.Opacity = 0;

        var slide = CreateAnimation(ClosedOffset, 0, EasingMode.EaseOut);
        DrawerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, slide);
        PanelContent.BeginAnimation(OpacityProperty, CreateAnimation(0, 1, EasingMode.EaseOut));
    }

    private void CollapseDrawer()
    {
        if (!IsLoaded || Visibility != Visibility.Visible)
            return;

        var slide = CreateAnimation(DrawerTransform.X, ClosedOffset, EasingMode.EaseIn);
        slide.Completed += (_, _) =>
        {
            if (viewModel?.IsPanelVisible != true)
                Visibility = Visibility.Collapsed;
        };
        DrawerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, slide);
        PanelContent.BeginAnimation(OpacityProperty, CreateAnimation(PanelContent.Opacity, 0, EasingMode.EaseIn));
    }

    private static DoubleAnimation CreateAnimation(double from, double to, EasingMode easingMode)
    {
        return new DoubleAnimation(from, to, AnimationDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = easingMode }
        };
    }
}
